using System.Globalization;
using System.Text.Json;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Persistence;

namespace CrawlForge.Audit.Templates;

/// <summary>
/// Audit-level template pass (FS-CRAWL-001 §7.2 step 5 cross-URL aggregation;
/// §7.20). Reads the audit's URL records and findings, assigns every HTML URL to
/// a template, then emits one site-wide finding per (template, rule) pair so a
/// problem shared by a template is reported once with its affected URLs.
/// </summary>
/// <remarks>
/// <para>
/// D14 site-pass pattern (like <c>DuplicateMetadataAnalyzer.AnalyzeSiteAsync</c>):
/// the engine invokes this once after the per-URL passes; findings carry
/// <c>UrlId = null</c> and list every affected URL in evidence. Reads STORED
/// facts only — <c>url_records</c> and <c>findings</c> — never re-fetches, so a
/// re-audit recomputes identical template groups offline (§7.2, §9.6). That
/// offline determinism is exactly the group-stability invariant.
/// </para>
/// <para>
/// Scale invariance (§7.6): paged enumeration of URL records and findings
/// (500 rows/page), with <see cref="TemplateSiteOptions.MaxFindings"/> bounding
/// the findings consumed. Deterministic output: groups ordered by template key
/// then rule key. Thread-safe: no mutable instance state.
/// </para>
/// </remarks>
public sealed class TemplateSiteAnalyzer
{
    private const int PageSize = 500;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IReadRepository<UrlRecordDto> _urls;
    private readonly IReadRepository<FindingDto> _findings;
    private readonly TemplateIdentifier _identifier;
    private readonly TemplateAggregator _aggregator;
    private readonly TemplateSiteOptions _options;

    /// <summary>Creates the site pass over the locked read repositories.</summary>
    /// <param name="urls">URL-record index (audit-scoped enumeration).</param>
    /// <param name="findings">Finding index (audit-scoped enumeration).</param>
    /// <param name="identifier">Template identifier; null builds one from <paramref name="options"/>.</param>
    /// <param name="aggregator">Template aggregator; null builds a default one.</param>
    /// <param name="options">Pass options (fingerprints, renames, bounds).</param>
    public TemplateSiteAnalyzer(
        IReadRepository<UrlRecordDto> urls,
        IReadRepository<FindingDto> findings,
        TemplateIdentifier? identifier = null,
        TemplateAggregator? aggregator = null,
        TemplateSiteOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(urls);
        ArgumentNullException.ThrowIfNull(findings);
        _urls = urls;
        _findings = findings;
        _options = options ?? TemplateSiteOptions.Default;
        _identifier = identifier ?? new TemplateIdentifier(new TemplateIdentificationOptions(
            Renames: _options.Renames));
        _aggregator = aggregator ?? new TemplateAggregator();
    }

    /// <summary>
    /// Runs the template site pass over one audit's stored facts.
    /// </summary>
    /// <param name="auditId">Audit identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// Template issue-group findings (<c>template.issue-group</c>), ordered by
    /// template key then rule key; empty when the audit has no HTML pages.
    /// </returns>
    public async Task<IReadOnlyList<FindingDraft>> AnalyzeSiteAsync(
        long auditId,
        CancellationToken cancellationToken = default)
    {
        var fingerprints = await LoadFingerprintsAsync(auditId, cancellationToken).ConfigureAwait(false);
        var groups = _identifier.Identify(fingerprints);
        var assignments = _identifier.Assign(fingerprints);

        var facts = await LoadIssueFactsAsync(auditId, cancellationToken).ConfigureAwait(false);
        var aggregated = _aggregator.GroupIssues(groups, facts);

        var findings = new List<FindingDraft>(aggregated.Count);
        foreach (var group in aggregated)
        {
            cancellationToken.ThrowIfCancellationRequested();
            findings.Add(new FindingDraft(
                TemplateRuleKeys.TemplateIssueGroup,
                group.Category,
                group.Severity,
                UrlId: null,
                JsonSerializer.Serialize(new
                {
                    templateKey = group.TemplateKey,
                    templateName = group.TemplateName,
                    ruleKey = group.RuleKey,
                    affectedUrlCount = group.AffectedUrlCount,
                    findingCount = group.FindingCount,
                    affectedUrls = group.AffectedUrls.Select(u => new { urlId = u.UrlId, url = u.Url }).ToArray(),
                }, JsonOptions),
                RecommendationKeys.ForRule(group.RuleKey)));
        }

        // The per-URL assignment annotation is derived from the same groups so
        // the UI can label any URL with its template (§7.20).
        foreach (var assignment in assignments)
        {
            cancellationToken.ThrowIfCancellationRequested();
            findings.Add(new FindingDraft(
                TemplateRuleKeys.Assignment,
                Contracts.Enums.AuditCategory.Content,
                Contracts.Enums.FindingSeverity.Notice,
                assignment.UrlId,
                JsonSerializer.Serialize(new
                {
                    templateKey = assignment.TemplateKey,
                    templateName = assignment.TemplateName,
                    signature = assignment.Signature,
                }, JsonOptions),
                RecommendationKeys.ForRule(TemplateRuleKeys.Assignment)));
        }

        return findings;
    }

    private async Task<IReadOnlyList<TemplateFingerprintInput>> LoadFingerprintsAsync(
        long auditId,
        CancellationToken cancellationToken)
    {
        var result = new List<TemplateFingerprintInput>();
        var offset = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = await _urls.ListAsync(new ListQuery(
                Offset: offset,
                Limit: PageSize,
                Filters: new Dictionary<string, string>
                {
                    ["auditId"] = auditId.ToString(CultureInfo.InvariantCulture),
                },
                SortBy: "id"), cancellationToken).ConfigureAwait(false);
            if (page.Items.Count == 0)
            {
                break;
            }

            foreach (var record in page.Items)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (record.StatusClass != Contracts.Enums.CrawlStatusClass.Success)
                {
                    continue;
                }

                var path = UrlPathPattern.Extract(record.CanonicalUrl);
                var signature = _options.Fingerprints is not null
                    && _options.Fingerprints.TryGetValue(record.Id, out var supplied)
                    ? supplied
                    : TemplateSignatureFallback(record, path);
                result.Add(new TemplateFingerprintInput(
                    record.Id,
                    record.CanonicalUrl,
                    signature,
                    path.Pattern,
                    path.Depth,
                    path.HasQuery,
                    path.QueryParameterNames));
            }

            offset += page.Items.Count;
            if (offset >= page.TotalCount)
            {
                break;
            }
        }

        return result;
    }

    private async Task<IReadOnlyList<TemplateIssueFact>> LoadIssueFactsAsync(
        long auditId,
        CancellationToken cancellationToken)
    {
        var result = new List<TemplateIssueFact>();
        var offset = 0;
        var consumed = 0;
        while (consumed < _options.MaxFindings)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = await _findings.ListAsync(new ListQuery(
                Offset: offset,
                Limit: PageSize,
                Filters: new Dictionary<string, string>
                {
                    ["auditId"] = auditId.ToString(CultureInfo.InvariantCulture),
                },
                SortBy: "id"), cancellationToken).ConfigureAwait(false);
            if (page.Items.Count == 0)
            {
                break;
            }

            foreach (var finding in page.Items)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (consumed >= _options.MaxFindings)
                {
                    break;
                }

                // Template annotations are derived, not source findings; the
                // assignment notice must not feed back into its own grouping.
                if (string.Equals(finding.RuleKey, TemplateRuleKeys.Assignment, StringComparison.Ordinal))
                {
                    continue;
                }

                consumed++;
                result.Add(new TemplateIssueFact(
                    finding.RuleKey,
                    finding.Category,
                    finding.Severity,
                    finding.UrlId,
                    UrlText(finding)));
            }

            offset += page.Items.Count;
            if (offset >= page.TotalCount)
            {
                break;
            }
        }

        return result;
    }

    private static string TemplateSignatureFallback(UrlRecordDto record, UrlPathFacts path)
    {
        // Without a parsed document the URL path pattern is the only structural
        // signal available; §7.20 makes URL path patterns the fallback for
        // template availability, so the signature degenerates to the pattern.
        return "path:" + path.Pattern;
    }

    private static string? UrlText(FindingDto finding)
    {
        try
        {
            using var document = JsonDocument.Parse(finding.EvidenceJson);
            if (document.RootElement.TryGetProperty("url", out var url)
                && url.ValueKind == JsonValueKind.String)
            {
                return url.GetString();
            }
        }
        catch (JsonException)
        {
            // Tolerant: evidence without a URL string contributes no URL text.
        }

        return null;
    }
}

/// <summary>
/// Options for <see cref="TemplateSiteAnalyzer"/>.
/// </summary>
/// <param name="Fingerprints">
/// Per-URL structural signatures keyed by URL id. The audit runner supplies the
/// parsed-document signatures; when a URL id is absent the pass falls back to
/// its URL path pattern (§7.20 fallback).
/// </param>
/// <param name="Renames">User template renames keyed by template key (§7.20).</param>
/// <param name="MaxFindings">Bound on findings consumed by the pass (scale invariance).</param>
public sealed record TemplateSiteOptions(
    IReadOnlyDictionary<long, string>? Fingerprints = null,
    IReadOnlyDictionary<string, string>? Renames = null,
    int MaxFindings = 100_000)
{
    /// <summary>Default options.</summary>
    public static TemplateSiteOptions Default { get; } = new();
}
