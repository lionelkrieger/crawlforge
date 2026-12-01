using System.Text.Json;
using System.Text.RegularExpressions;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.Indexability.SiteTypes;

/// <summary>
/// One uncrawlable postback control observed on a page (FS-CRAWL-001 §7.19,
/// §5.5): an ASP.NET WebForms postback trigger — <c>javascript:__doPostBack(...)</c>
/// or <c>WebForm_DoPostBackWithOptions(...)</c> — which performs a form POST
/// instead of a crawlable GET navigation.
/// </summary>
/// <param name="ControlId">The postback event target (first quoted argument, e.g. <c>ctl00$lnkProducts</c>); null when not derivable.</param>
/// <param name="AnchorText">Visible control text, whitespace-collapsed; null when empty.</param>
/// <param name="Trigger">The triggering attribute value (href or onclick), bounded.</param>
/// <param name="Mechanism">__doPostBack or WebForm_DoPostBackWithOptions.</param>
/// <param name="Source">Capture the control was observed in: raw, rendered or both.</param>
public sealed record PostbackControlFact(
    string? ControlId,
    string? AnchorText,
    string Trigger,
    string Mechanism,
    string Source);

/// <summary>
/// Postback detection result: the control facts plus the locked-shape
/// navigation-inventory rows (WP-11-A1, D-028 R3; <see cref="NavigationInventoryRow"/>).
/// Producer persistence (one NavigationInventory content artifact per URL,
/// camelCase JSON array) is engine wiring owned by WP-11-02/05 — this detector
/// only produces the rows.
/// </summary>
/// <param name="Controls">Distinct postback controls ordered by trigger (ordinal).</param>
/// <param name="InventoryRows">One row per control: Control / Reason="postback" / Page.</param>
public sealed record PostbackDetection(
    IReadOnlyList<PostbackControlFact> Controls,
    IReadOnlyList<NavigationInventoryRow> InventoryRows);

/// <summary>
/// Postback navigation rule (FS-CRAWL-001 §7.19, §5.5; CAP-A-X15; fixture trap
/// postback-links): <c>__doPostBack</c> / ViewState postback links are recorded
/// as uncrawlable navigation with source URL and control identifier, and are
/// NEVER followed. The crawl-side guarantee already holds structurally — link
/// discovery admits only http/https schemes (AuditExecutionEngine.DiscoverLinksAsync) —
/// so this rule reports and inventories; it never enqueues.
/// </summary>
/// <remarks>
/// Pure function of the stored page context: no network, no database reads;
/// re-runs identically from stored artifacts on re-audit (§9.6). Reported per
/// page; the evidence carries the page's URL pattern for the §7.19 per-pattern
/// grouping (site-wide pattern aggregation is a later site pass).
/// </remarks>
public sealed partial class PostbackNavigationDetector
{
    private const int MaxTriggerLength = 200;

    private static readonly JsonSerializerOptions EvidenceOptions = new(JsonSerializerDefaults.Web);

    private readonly SiteTypeOptions _options;

    /// <summary>Creates the detector with local configuration.</summary>
    /// <param name="options">Site-type options; null uses bundled defaults.</param>
    /// <exception cref="ArgumentOutOfRangeException">An option bound is invalid.</exception>
    public PostbackNavigationDetector(SiteTypeOptions? options = null)
    {
        _options = options ?? SiteTypeOptions.Default;
        _options.Validate();
    }

    /// <summary>Detects the postback controls evidenced by the stored documents.</summary>
    /// <param name="context">Stored page context.</param>
    /// <returns>Control facts and navigation-inventory rows; empty when the page has no postback navigation.</returns>
    public PostbackDetection DetectPostbacks(PageAuditContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var controls = new Dictionary<string, PostbackControlFact>(StringComparer.Ordinal);
        CollectControls(context.Document, "raw", controls);
        CollectControls(context.RenderedDocument, "rendered", controls);

        PostbackControlFact[] ordered = controls.Values.OrderBy(c => c.Trigger, StringComparer.Ordinal).ToArray();
        NavigationInventoryRow[] rows = ordered.Select(c => new NavigationInventoryRow(
            Control: c.AnchorText ?? c.ControlId ?? Bound(c.Trigger),
            Reason: "postback",
            Page: context.Url.CanonicalUrl)).ToArray();

        return new PostbackDetection(ordered, rows);
    }

    /// <summary>
    /// Produces the <c>navigation.postback</c> finding when postback controls
    /// are detected (one finding per page, listing the controls).
    /// </summary>
    /// <param name="context">Stored page context.</param>
    /// <param name="detection">Detection result from <see cref="DetectPostbacks"/>.</param>
    /// <returns>The finding draft, or null when no postback control was detected.</returns>
    public FindingDraft? CreateFinding(PageAuditContext context, PostbackDetection detection)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(detection);

        if (detection.Controls.Count == 0)
        {
            return null;
        }

        int boundedCount = Math.Min(detection.Controls.Count, _options.MaxEvidenceEntries);
        var evidenceControls = detection.Controls.Take(boundedCount).Select(c => new
        {
            controlId = c.ControlId,
            anchorText = c.AnchorText,
            trigger = c.Trigger,
            mechanism = c.Mechanism,
            source = c.Source,
        }).ToArray();

        return new FindingDraft(
            FindingRuleKeys.NavigationPostback,
            AuditCategory.Linking,
            FindingSeverity.Warning,
            context.Url.Id,
            JsonSerializer.Serialize(new
            {
                message = $"Uncrawlable postback navigation: {detection.Controls.Count} postback control(s) (__doPostBack / WebForm_DoPostBackWithOptions) perform form POSTs and cannot be followed by a crawler; they are inventoried as uncrawlable navigation, never followed.",
                pageUrl = context.Url.CanonicalUrl,
                urlPattern = UrlPattern(context.Url.CanonicalUrl),
                controlCount = detection.Controls.Count,
                controls = evidenceControls,
                controlsTruncated = detection.Controls.Count > boundedCount,
            }, EvidenceOptions),
            RecommendationKeys.ForRule(FindingRuleKeys.NavigationPostback));
    }

    /// <summary>
    /// Serializes inventory rows in the LOCKED storage shape (WP-11-A1,
    /// RenderingContracts NavigationInventoryRow remarks): a camelCase JSON
    /// array, the exact shape the audits.getNavigationInventory read route
    /// deserializes. Provided so the WP-11-05 producer persists byte-compatible
    /// rows (NetworkWaterfall precedent: the producer's serializer is the read
    /// authority).
    /// </summary>
    /// <param name="rows">Inventory rows to serialize.</param>
    /// <returns>camelCase JSON array payload.</returns>
    public static string ToInventoryJson(IReadOnlyList<NavigationInventoryRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return JsonSerializer.Serialize(rows, EvidenceOptions);
    }

    private static void CollectControls(
        DomDocument? document,
        string source,
        Dictionary<string, PostbackControlFact> controls)
    {
        if (document is null)
        {
            return;
        }

        foreach (DomNode node in DomTraversal.EnumerateElements(document))
        {
            // Anchor hrefs: javascript:__doPostBack(...) / WebForm_DoPostBackWithOptions(...).
            if (string.Equals(node.TagName, "a", StringComparison.OrdinalIgnoreCase))
            {
                string? href = DomTraversal.Attribute(node, "href");
                if (TryPostbackFact(href, node.TextContent, out PostbackControlFact? hrefFact))
                {
                    Merge(controls, hrefFact!, source);
                }
            }

            // onclick triggers on any element (buttons, inputs, spans).
            string? onclick = DomTraversal.Attribute(node, "onclick");
            if (TryPostbackFact(onclick, node.TextContent, out PostbackControlFact? onclickFact))
            {
                Merge(controls, onclickFact!, source);
            }
        }
    }

    private static bool TryPostbackFact(string? trigger, string controlText, out PostbackControlFact? fact)
    {
        fact = null;
        if (string.IsNullOrWhiteSpace(trigger))
        {
            return false;
        }

        string trimmed = trigger.Trim();
        string code = trimmed.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)
            ? trimmed["javascript:".Length..]
            : trimmed;

        string? mechanism = null;
        if (code.Contains("WebForm_DoPostBackWithOptions", StringComparison.OrdinalIgnoreCase))
        {
            mechanism = "WebForm_DoPostBackWithOptions";
        }
        else if (code.Contains("__doPostBack", StringComparison.OrdinalIgnoreCase))
        {
            mechanism = "__doPostBack";
        }

        if (mechanism is null)
        {
            return false;
        }

        // The event target is the first quoted argument in both WebForms shapes:
        // __doPostBack('ctl00$lnkProducts','') and
        // WebForm_DoPostBackWithOptions(new WebForm_PostBackOptions('ctl00$lnkAbout', ...)).
        Match quote = FirstQuotedArgument().Match(code);
        string? controlId = quote.Success && quote.Groups[1].Value.Length > 0 ? quote.Groups[1].Value : null;
        string? text = DomTraversal.CollapseWhitespace(controlText);

        fact = new PostbackControlFact(
            controlId,
            string.IsNullOrEmpty(text) ? null : text,
            Bound(trimmed),
            mechanism,
            source: string.Empty);
        return true;
    }

    private static void Merge(Dictionary<string, PostbackControlFact> controls, PostbackControlFact fact, string source)
    {
        if (controls.TryGetValue(fact.Trigger, out PostbackControlFact? existing))
        {
            if (!string.Equals(existing.Source, source, StringComparison.Ordinal)
                && !string.Equals(existing.Source, "both", StringComparison.Ordinal))
            {
                controls[fact.Trigger] = existing with { Source = "both" };
            }
        }
        else
        {
            controls[fact.Trigger] = fact with { Source = source };
        }
    }

    /// <summary>
    /// The page's URL pattern for §7.19 per-pattern reporting: file paths group
    /// by extension (<c>/pages/*.aspx</c>), extensionless paths by directory.
    /// </summary>
    private static string UrlPattern(string pageUrl)
    {
        if (!Uri.TryCreate(pageUrl, UriKind.Absolute, out Uri? uri))
        {
            return pageUrl;
        }

        string path = uri.AbsolutePath;
        int lastSlash = path.LastIndexOf('/');
        string directory = lastSlash >= 0 ? path[..(lastSlash + 1)] : "/";
        string file = lastSlash >= 0 ? path[(lastSlash + 1)..] : path;
        int dot = file.LastIndexOf('.');
        return dot > 0
            ? directory + "*" + file[dot..]
            : directory + "*";
    }

    private static string Bound(string value) =>
        value.Length <= MaxTriggerLength ? value : value[..MaxTriggerLength];

    [GeneratedRegex(@"['""]([^'""]*)['""]")]
    private static partial Regex FirstQuotedArgument();
}
