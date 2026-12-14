using System.Globalization;
using System.Text.Json;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;

namespace CrawlForge.Audit.Segmentation;

/// <summary>
/// Audit-level segment pass (FS-CRAWL-001 §8.7 "Segments"): evaluates every
/// saved segment over the audit's stored URL records and emits per-URL
/// membership annotations plus one site-wide summary finding per segment
/// (dashboard counts).
/// </summary>
/// <remarks>
/// D14 site-pass pattern: invoked once after the per-URL passes; reads STORED
/// URL records and findings only, so a re-audit recomputes identical membership
/// offline (§9.6). Deterministic: candidates ordered by URL id; summaries ordered
/// by segment key. Thread-safe: no mutable instance state.
/// </remarks>
public sealed class SegmentSiteAnalyzer
{
    private const int PageSize = 500;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IReadRepository<UrlRecordDto> _urls;
    private readonly IReadRepository<FindingDto> _findings;
    private readonly SegmentEvaluator _evaluator;
    private readonly SegmentOptions _options;

    /// <summary>Creates the site pass.</summary>
    /// <param name="urls">URL-record index (audit-scoped enumeration).</param>
    /// <param name="findings">Finding index (audit-scoped enumeration).</param>
    /// <param name="evaluator">Segment evaluator; null builds a default one.</param>
    /// <param name="options">Evaluation bounds.</param>
    public SegmentSiteAnalyzer(
        IReadRepository<UrlRecordDto> urls,
        IReadRepository<FindingDto> findings,
        SegmentEvaluator? evaluator = null,
        SegmentOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(urls);
        ArgumentNullException.ThrowIfNull(findings);
        _urls = urls;
        _findings = findings;
        _evaluator = evaluator ?? new SegmentEvaluator();
        _options = options ?? SegmentOptions.Default;
    }

    /// <summary>
    /// Runs segment evaluation and emits membership and summary findings.
    /// </summary>
    /// <param name="auditId">Audit identifier.</param>
    /// <param name="segments">Saved segments to apply.</param>
    /// <param name="templateKeys">Optional template key per URL id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// Per-URL membership annotations followed by one summary finding per
    /// segment, ordered by segment key.
    /// </returns>
    public async Task<IReadOnlyList<FindingDraft>> AnalyzeSiteAsync(
        long auditId,
        IReadOnlyList<SegmentDefinition> segments,
        IReadOnlyDictionary<long, string>? templateKeys = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(segments);

        var candidates = await LoadCandidatesAsync(auditId, cancellationToken).ConfigureAwait(false);
        var tallies = await LoadFindingTalliesAsync(auditId, cancellationToken).ConfigureAwait(false);

        var findings = new List<FindingDraft>();
        foreach (var segment in segments.OrderBy(s => s.Key, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var matches = _evaluator.Evaluate(segment, candidates, _options);
            foreach (var match in matches)
            {
                cancellationToken.ThrowIfCancellationRequested();
                findings.Add(new FindingDraft(
                    SegmentRuleKeys.Membership,
                    AuditCategory.Custom,
                    FindingSeverity.Notice,
                    match.UrlId,
                    JsonSerializer.Serialize(new
                    {
                        segmentKey = match.SegmentKey,
                        included = match.Included,
                        matchedInclude = match.MatchedInclude,
                        matchedExclude = match.MatchedExclude,
                    }, JsonOptions),
                    RecommendationKeys.ForRule(SegmentRuleKeys.Membership)));
            }

            var indexable = candidates.ToDictionary(c => c.UrlId, c => c.IsIndexable);
            var aggregate = SegmentEvaluator.Aggregate(
                segment,
                matches,
                tallies,
                indexable,
                templateKeys);
            findings.Add(new FindingDraft(
                SegmentRuleKeys.SegmentSummary,
                AuditCategory.Custom,
                FindingSeverity.Notice,
                UrlId: null,
                JsonSerializer.Serialize(new
                {
                    segmentKey = aggregate.SegmentKey,
                    segmentName = aggregate.SegmentName,
                    matchedUrlCount = aggregate.MatchedUrlCount,
                    indexableUrlCount = aggregate.IndexableUrlCount,
                    errorCount = aggregate.ErrorCount,
                    warningCount = aggregate.WarningCount,
                    noticeCount = aggregate.NoticeCount,
                    templateCounts = aggregate.TemplateCounts,
                }, JsonOptions),
                RecommendationKeys.ForRule(SegmentRuleKeys.SegmentSummary)));
        }

        return findings;
    }

    private async Task<IReadOnlyList<SegmentCandidate>> LoadCandidatesAsync(
        long auditId,
        CancellationToken cancellationToken)
    {
        var result = new List<SegmentCandidate>();
        var offset = 0;
        while (result.Count < _options.MaxEvaluatedUrls)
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
                if (result.Count >= _options.MaxEvaluatedUrls)
                {
                    break;
                }

                result.Add(SegmentCandidateFactory.FromUrlRecord(record));
            }

            offset += page.Items.Count;
            if (offset >= page.TotalCount)
            {
                break;
            }
        }

        return result;
    }

    private async Task<IReadOnlyDictionary<long, FindingTally>> LoadFindingTalliesAsync(
        long auditId,
        CancellationToken cancellationToken)
    {
        var tallies = new Dictionary<long, FindingTally>();
        var offset = 0;
        while (true)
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
                if (finding.UrlId is not { } urlId)
                {
                    continue;
                }

                if (!tallies.TryGetValue(urlId, out var tally))
                {
                    tally = new FindingTally(0, 0, 0);
                }

                tally = finding.Severity switch
                {
                    FindingSeverity.Error => tally with { Errors = tally.Errors + 1 },
                    FindingSeverity.Warning => tally with { Warnings = tally.Warnings + 1 },
                    FindingSeverity.Notice => tally with { Notices = tally.Notices + 1 },
                    _ => tally,
                };
                tallies[urlId] = tally;
            }

            offset += page.Items.Count;
            if (offset >= page.TotalCount)
            {
                break;
            }
        }

        return tallies;
    }
}
