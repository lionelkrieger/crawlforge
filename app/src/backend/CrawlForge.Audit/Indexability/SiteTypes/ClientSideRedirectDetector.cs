using System.Globalization;
using System.Text.Json;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.Indexability.SiteTypes;

/// <summary>
/// One client-side redirect observed for a page (FS-CRAWL-001 §7.19, CR-009):
/// a navigation performed by script after load — meta-refresh execution or a
/// JS location/history change (frame navigation) — with its target and timing.
/// </summary>
/// <param name="TargetUrl">Absolute navigation target.</param>
/// <param name="Mechanism">meta-refresh or script-navigation.</param>
/// <param name="DelayMs">Observed/declared delay after load in milliseconds; null when not derivable.</param>
/// <param name="Source">Evidence source: raw, rendered or waterfall.</param>
/// <param name="ObservedInWaterfall">True when the captured network waterfall also shows the target document request.</param>
public sealed record ClientSideRedirectFact(
    string TargetUrl,
    string Mechanism,
    long? DelayMs,
    string Source,
    bool ObservedInWaterfall);

/// <summary>
/// Client-side redirect detection result. The facts are the reusable evidence
/// for the redirect-chain seam (§7.19 "a distinct redirect type in the redirect
/// chain, with timing"): the chain store itself is engine wiring, not this
/// analyzer's responsibility.
/// </summary>
/// <param name="Redirects">Distinct targets, ordered by target URL (ordinal).</param>
public sealed record ClientSideRedirectDetection(IReadOnlyList<ClientSideRedirectFact> Redirects);

/// <summary>
/// Client-side redirect rule (FS-CRAWL-001 §7.19; CAP-B-X05; fixture trap
/// client-side-redirect): navigations performed by script after load are
/// reported as a distinct redirect type with target evidence and timing.
/// Two stored-evidence sources are used, both offline:
/// <list type="number">
/// <item>meta-refresh directives in the stored documents (declared delay + target);</item>
/// <item>the captured CDP network waterfall (<see cref="PageAuditContext.CapturedRequests"/>):
/// GET text/html document requests to a different URL after the initial page
/// load — the JS location-change / frame-navigation signature (the fixture's
/// 300 ms <c>location.replace</c>). iframe/frame sources present in either
/// document are excluded so embedded frames are not misreported as redirects.</item>
/// </list>
/// </summary>
/// <remarks>
/// Pure function of the stored page context: no network, no database reads;
/// re-runs identically from stored artifacts on re-audit (§9.6). HTTP-level
/// redirect chains remain the fetching seam's record (§5.4); this rule covers
/// only script-performed navigations.
/// <para>
/// Evidence-shape limitation (WP-11-01 hand-off): the locked
/// <see cref="ProxyCapturedRequest"/> shape carries no CDP resource type, so a
/// post-load GET of an HTML partial (fetch/XHR) is indistinguishable from a
/// main-frame navigation here; iframe/frame sources are excluded, and a future
/// additive resource-type carrier would sharpen the classification.
/// </para>
/// </remarks>
public sealed class ClientSideRedirectDetector
{
    private static readonly JsonSerializerOptions EvidenceOptions = new(JsonSerializerDefaults.Web);

    private static readonly string[] FrameTags = ["iframe", "frame"];

    private readonly SiteTypeOptions _options;

    /// <summary>Creates the detector with local configuration.</summary>
    /// <param name="options">Site-type options; null uses bundled defaults.</param>
    /// <exception cref="ArgumentOutOfRangeException">An option bound is invalid.</exception>
    public ClientSideRedirectDetector(SiteTypeOptions? options = null)
    {
        _options = options ?? SiteTypeOptions.Default;
        _options.Validate();
    }

    /// <summary>Detects the client-side redirects evidenced by the stored page context.</summary>
    /// <param name="context">Stored page context.</param>
    /// <returns>Distinct redirect targets ordered by URL; empty when none are evidenced.</returns>
    public ClientSideRedirectDetection DetectRedirects(PageAuditContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        string pageUrl = context.Url.CanonicalUrl;
        var facts = new Dictionary<string, ClientSideRedirectFact>(StringComparer.OrdinalIgnoreCase);

        // 1. Meta-refresh directives (raw preferred; rendered corroboration).
        CollectMetaRefresh(context.Document, pageUrl, "raw", facts);
        CollectMetaRefresh(context.RenderedDocument, pageUrl, "rendered", facts);

        // 2. Script-performed document navigations from the captured waterfall.
        CollectWaterfallNavigations(context, pageUrl, facts);

        return new ClientSideRedirectDetection(
            facts.Values.OrderBy(f => f.TargetUrl, StringComparer.OrdinalIgnoreCase).ToArray());
    }

    /// <summary>
    /// Produces one <c>redirect.client-side</c> finding per distinct target.
    /// </summary>
    /// <param name="context">Stored page context.</param>
    /// <param name="detection">Detection result from <see cref="DetectRedirects"/>.</param>
    /// <returns>Finding drafts; empty when no client-side redirect is evidenced.</returns>
    public IReadOnlyList<FindingDraft> CreateFindings(PageAuditContext context, ClientSideRedirectDetection detection)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(detection);

        var findings = new List<FindingDraft>();
        foreach (ClientSideRedirectFact fact in detection.Redirects.Take(_options.MaxEvidenceEntries))
        {
            string timing = fact.DelayMs is { } ms
                ? string.Format(CultureInfo.InvariantCulture, " after ~{0} ms", ms)
                : string.Empty;
            string message = string.Format(
                CultureInfo.InvariantCulture,
                "Client-side redirect: script navigated to {0} ({1}){2}; recorded as a distinct client-side redirect type, not an HTTP redirect.",
                fact.TargetUrl,
                fact.Mechanism,
                timing);

            findings.Add(new FindingDraft(
                FindingRuleKeys.RedirectClientSide,
                AuditCategory.Indexability,
                FindingSeverity.Warning,
                context.Url.Id,
                JsonSerializer.Serialize(new
                {
                    message,
                    pageUrl = context.Url.CanonicalUrl,
                    targetUrl = fact.TargetUrl,
                    mechanism = fact.Mechanism,
                    delayMs = fact.DelayMs,
                    source = fact.Source,
                    observedInWaterfall = fact.ObservedInWaterfall,
                    redirectType = "client-side",
                }, EvidenceOptions),
                RecommendationKeys.ForRule(FindingRuleKeys.RedirectClientSide)));
        }

        return findings;
    }

    private static void CollectMetaRefresh(
        DomDocument? document,
        string pageUrl,
        string source,
        Dictionary<string, ClientSideRedirectFact> facts)
    {
        if (document is null || !Uri.TryCreate(pageUrl, UriKind.Absolute, out Uri? baseUri))
        {
            return;
        }

        foreach (DomNode meta in DomTraversal.Elements(document, "meta"))
        {
            string? httpEquiv = DomTraversal.Attribute(meta, "http-equiv");
            if (!string.Equals(httpEquiv?.Trim(), "refresh", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string? content = DomTraversal.Attribute(meta, "content");
            if (!TryParseMetaRefresh(content, baseUri, out Uri? target, out long delayMs))
            {
                continue;
            }

            string targetUrl = target!.ToString();
            if (SameDocumentTarget(targetUrl, pageUrl))
            {
                continue; // A refresh back to the same document is not a redirect.
            }

            if (facts.TryGetValue(targetUrl, out ClientSideRedirectFact? existing))
            {
                if (!string.Equals(existing.Source, source, StringComparison.Ordinal)
                    && !string.Equals(existing.Source, "both", StringComparison.Ordinal))
                {
                    facts[targetUrl] = existing with { Source = "both" };
                }
            }
            else
            {
                facts[targetUrl] = new ClientSideRedirectFact(targetUrl, "meta-refresh", delayMs, source, false);
            }
        }
    }

    private void CollectWaterfallNavigations(
        PageAuditContext context,
        string pageUrl,
        Dictionary<string, ClientSideRedirectFact> facts)
    {
        IReadOnlyList<ProxyCapturedRequest>? requests = context.CapturedRequests;
        if (requests is null || requests.Count == 0 || !Uri.TryCreate(pageUrl, UriKind.Absolute, out Uri? baseUri))
        {
            return;
        }

        // Embedded frames are not main-frame redirects (§7.19 frame navigation
        // means the top-level frame). Exclude every iframe/frame source.
        var frameSources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        CollectFrameSources(context.Document, baseUri, frameSources);
        CollectFrameSources(context.RenderedDocument, baseUri, frameSources);

        // Baseline: the initial document request for this page; fallback to the
        // earliest captured request when the initial load is not in the window.
        DateTimeOffset? baseline = null;
        foreach (ProxyCapturedRequest request in requests)
        {
            if (SameDocumentTarget(request.Url, pageUrl))
            {
                baseline = baseline is null || request.CapturedAt < baseline ? request.CapturedAt : baseline;
            }
        }

        baseline ??= requests.Min(r => r.CapturedAt);

        foreach (ProxyCapturedRequest request in requests)
        {
            if (!string.Equals(request.Method, "GET", StringComparison.OrdinalIgnoreCase)
                || !IsHtmlContent(request.ContentType)
                || !Uri.TryCreate(request.Url, UriKind.Absolute, out Uri? target)
                || (target.Scheme != Uri.UriSchemeHttp && target.Scheme != Uri.UriSchemeHttps))
            {
                continue;
            }

            string targetUrl = target.ToString();
            if (SameDocumentTarget(targetUrl, pageUrl)
                || frameSources.Contains(targetUrl)
                || request.CapturedAt < baseline)
            {
                // Pre-load traffic (e.g. service-worker precache) cannot be a
                // post-load script navigation.
                continue;
            }

            long delayMs = (long)Math.Round((request.CapturedAt - baseline.Value).TotalMilliseconds);

            if (facts.TryGetValue(targetUrl, out ClientSideRedirectFact? existing))
            {
                // Meta-refresh already declared this target: the waterfall
                // corroborates the execution (and supplies measured timing when
                // the declaration had none).
                facts[targetUrl] = existing with
                {
                    ObservedInWaterfall = true,
                    DelayMs = existing.DelayMs ?? delayMs,
                };
            }
            else
            {
                facts[targetUrl] = new ClientSideRedirectFact(targetUrl, "script-navigation", delayMs, "waterfall", true);
            }
        }
    }

    private static void CollectFrameSources(DomDocument? document, Uri baseUri, HashSet<string> frameSources)
    {
        if (document is null)
        {
            return;
        }

        foreach (string tag in FrameTags)
        {
            foreach (DomNode frame in DomTraversal.Elements(document, tag))
            {
                string? src = DomTraversal.Attribute(frame, "src");
                if (!string.IsNullOrWhiteSpace(src) && Uri.TryCreate(baseUri, src.Trim(), out Uri? resolved))
                {
                    frameSources.Add(resolved.ToString());
                }
            }
        }
    }

    /// <summary>
    /// Parses a meta-refresh content value: <c>seconds;url=target</c> (the URL
    /// part is optional and may be quoted). A bare delay (reload) yields no target.
    /// </summary>
    private static bool TryParseMetaRefresh(string? content, Uri baseUri, out Uri? target, out long delayMs)
    {
        target = null;
        delayMs = 0;
        if (string.IsNullOrWhiteSpace(content))
        {
            return false;
        }

        string[] parts = content.Split(';', 2);
        if (!double.TryParse(parts[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds)
            || seconds < 0)
        {
            return false;
        }

        delayMs = (long)Math.Round(seconds * 1000);
        if (parts.Length < 2)
        {
            return false;
        }

        string urlPart = parts[1].Trim();
        if (urlPart.StartsWith("url=", StringComparison.OrdinalIgnoreCase))
        {
            urlPart = urlPart[4..].Trim();
        }

        urlPart = urlPart.Trim('\'', '"');
        if (urlPart.Length == 0 || !Uri.TryCreate(baseUri, urlPart, out Uri? resolved))
        {
            return false;
        }

        if (resolved.Scheme != Uri.UriSchemeHttp && resolved.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        target = resolved;
        return true;
    }

    /// <summary>
    /// True when two URLs address the same document (scheme/host/path/query equal,
    /// fragment ignored): a fragment-only change is hash routing, not a redirect.
    /// </summary>
    private static bool SameDocumentTarget(string left, string right)
    {
        if (!Uri.TryCreate(left, UriKind.Absolute, out Uri? leftUri)
            || !Uri.TryCreate(right, UriKind.Absolute, out Uri? rightUri))
        {
            return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
        }

        return Uri.Compare(leftUri, rightUri, UriComponents.SchemeAndServer | UriComponents.PathAndQuery, UriFormat.SafeUnescaped, StringComparison.OrdinalIgnoreCase) == 0;
    }

    private static bool IsHtmlContent(string? contentType) =>
        contentType is not null
        && (contentType.Contains("text/html", StringComparison.OrdinalIgnoreCase)
            || contentType.Contains("application/xhtml+xml", StringComparison.OrdinalIgnoreCase));
}
