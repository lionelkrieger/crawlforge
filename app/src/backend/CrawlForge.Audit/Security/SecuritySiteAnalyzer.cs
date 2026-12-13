using System.Globalization;
using System.Text.Json;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;

namespace CrawlForge.Audit.Security;

/// <summary>
/// Site-wide HTTPS-redirect aggregation pass (FS-CRAWL-001 §7.4 Security &amp;
/// protocol row: "absent HTTP-to-HTTPS redirection"; §7.6: aggregation passes
/// run once over indexed views; §7.5: a finding may carry a site-wide scope
/// marker). CAP-D2-111.
/// </summary>
/// <remarks>
/// <para>
/// A redirect is a property of the host, not of one page, so this is deliberately
/// NOT part of the per-URL <see cref="SecurityRuleAnalyzer"/> pass: a per-URL
/// "no redirect" finding would be indistinguishable from the non-HTTPS-page
/// finding and would be emitted once per URL. The engine invokes this pass once
/// per audit (the same shape as <c>DuplicateMetadataAnalyzer.AnalyzeSiteAsync</c>)
/// and emits ONE site-wide finding with <c>UrlId = null</c> when at least one
/// fetched page was served over HTTP without being redirected to HTTPS.
/// </para>
/// <para>
/// Evidence source is STORED facts only — <c>url_records.canonical_url</c>,
/// <c>url_records.timing_json.finalUrl</c> and <c>final_status_code</c> — never a
/// re-fetch, so a re-audit recomputes identically offline (§9.6). Scale-invariant:
/// paged enumeration (500 rows/page) and a bounded evidence sample (50 URLs); only
/// the qualifying urlId/URL pairs are held, never page bodies.
/// </para>
/// <para>
/// Registration/invocation is a WP-12-17 wiring seam (see the WP-12-03 handoff).
/// </para>
/// </remarks>
public sealed class SecuritySiteAnalyzer
{
    private const int PageSize = 500;
    private const int EvidenceSampleLimit = 50;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IReadRepository<UrlRecordDto> _urls;
    private readonly SecurityRuleOptions _options;

    /// <summary>Creates the site pass over the locked URL-record read repository.</summary>
    /// <param name="urls">URL-record index (audit-scoped enumeration).</param>
    /// <param name="options">Security options; null uses the bundled defaults.</param>
    public SecuritySiteAnalyzer(IReadRepository<UrlRecordDto> urls, SecurityRuleOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(urls);
        _urls = urls;
        _options = options ?? SecurityRuleOptions.Default;
        _options.Validate();
    }

    /// <summary>
    /// Runs the site pass once for an audit.
    /// </summary>
    /// <param name="auditId">Audit whose URL records are examined.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// Zero or one site-wide finding: the audit serves at least one page over
    /// HTTP without an HTTP-to-HTTPS redirect.
    /// </returns>
    public async Task<IReadOnlyList<FindingDraft>> AnalyzeSiteAsync(
        long auditId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_options.Enabled || !_options.HttpsUsage)
        {
            return [];
        }

        var affected = new List<(long UrlId, string Url, string? FinalUrl)>();
        var offset = 0;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = await _urls.ListAsync(new ListQuery(
                Limit: PageSize,
                Offset: offset,
                Filters: new Dictionary<string, string>
                {
                    ["auditId"] = auditId.ToString(CultureInfo.InvariantCulture),
                }), cancellationToken).ConfigureAwait(false);

            foreach (var url in page.Items)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (ServedOverHttpWithoutUpgrade(url))
                {
                    affected.Add((url.Id, url.CanonicalUrl, FinalUrlFromTiming(url.TimingJson)));
                }
            }

            offset += page.Items.Count;
            if (page.Items.Count < PageSize || offset >= page.TotalCount)
            {
                break;
            }
        }

        if (affected.Count == 0)
        {
            return [];
        }

        var evidence = JsonSerializer.Serialize(new
        {
            check = "missing-https-redirect",
            auditId,
            affectedCount = affected.Count,
            urls = affected
                .Take(EvidenceSampleLimit)
                .Select(item => new { urlId = item.UrlId, url = item.Url, finalUrl = item.FinalUrl })
                .ToArray(),
            recommendation = "Redirect HTTP requests to HTTPS (301/308) and enable HSTS.",
        }, JsonOptions);

        return
        [
            new FindingDraft(
                SecurityRuleKeys.HttpsUsage,
                AuditCategory.SecurityAndProtocol,
                FindingSeverity.Notice,
                UrlId: null,
                evidence,
                RecommendationKeys.ForRule(SecurityRuleKeys.HttpsUsage)),
        ];
    }

    /// <summary>
    /// A URL qualifies when its recorded source URL is HTTP, it was actually
    /// fetched, and the recorded fetch outcome did not end on HTTPS (a missing
    /// outcome counts as "not upgraded": nothing in the stored facts proves a
    /// redirect).
    /// </summary>
    private static bool ServedOverHttpWithoutUpgrade(UrlRecordDto url)
    {
        if (url.FinalStatusCode is null)
        {
            return false;
        }

        if (!string.Equals(SchemeOf(url.CanonicalUrl), Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var finalUrl = FinalUrlFromTiming(url.TimingJson);
        return finalUrl is null
            || !string.Equals(SchemeOf(finalUrl), Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
    }

    private static string? SchemeOf(string? url) =>
        url is not null && Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Scheme : null;

    private static string? FinalUrlFromTiming(string? timingJson)
    {
        if (string.IsNullOrWhiteSpace(timingJson))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(timingJson);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("finalUrl", out var element)
                || element.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            var value = element.GetString();
            return Uri.TryCreate(value, UriKind.Absolute, out _) ? value : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
