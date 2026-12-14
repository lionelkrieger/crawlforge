using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.Scoring;

/// <summary>
/// Crawl counters projected onto the consumer wire keys (FS-CRAWL-001 §10.3).
/// Mirrors <c>AuditWireMapper.ParseCounters</c>: the engine producer stores
/// <c>discovered/fetched/analyzed/failed</c> while the frozen wire carries
/// <c>queued/fetched/error/blocked</c> plus the additive <c>wafBlocked</c>
/// sub-count. Kept in the scoring area so history/trend reads agree with the
/// REST and hub snapshots key-for-key.
/// </summary>
/// <param name="Queued">URLs waiting in the frontier.</param>
/// <param name="Fetched">URLs fetched successfully.</param>
/// <param name="Error">URLs that ended in errors.</param>
/// <param name="Blocked">URLs blocked (robots/WAF).</param>
/// <param name="WafBlocked">Additive WAF sub-count, when the producer stored it.</param>
public sealed record AuditCountersSnapshot(
    long Queued,
    long Fetched,
    long Error,
    long Blocked,
    long? WafBlocked);

/// <summary>
/// One category score carried on a history row (FS-CRAWL-001 §8.1).
/// </summary>
/// <param name="Category">Scored category.</param>
/// <param name="Score">Score value (0–100).</param>
/// <param name="FindingCount">Non-suppressed finding count backing the score.</param>
public sealed record AuditCategoryScore(AuditCategory Category, double Score, int FindingCount);

/// <summary>
/// One audit-history row (FS-CRAWL-001 §8.2 "Scores" cross-audit trend and
/// §9.5 retention reporting): identity, lifecycle, counters, and the stored
/// score snapshot. Fully offline — assembled from <c>audits</c> and
/// <c>audit_scores</c>; no URL is fetched and no content artifact is required.
/// </summary>
/// <param name="AuditId">Audit reference.</param>
/// <param name="ProjectId">Owning project reference.</param>
/// <param name="State">Lifecycle state.</param>
/// <param name="StartedAt">Start timestamp, when started.</param>
/// <param name="CompletedAt">Finish timestamp, when finished.</param>
/// <param name="Counters">Crawl counters on the consumer wire keys.</param>
/// <param name="OverallScore">Stored overall score, when recorded.</param>
/// <param name="Categories">Stored per-category scores, when recorded.</param>
public sealed record AuditHistoryEntry(
    long AuditId,
    long ProjectId,
    AuditStatus State,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    AuditCountersSnapshot Counters,
    double? OverallScore,
    IReadOnlyList<AuditCategoryScore> Categories);

/// <summary>
/// One point of the cross-audit score trend (FS-CRAWL-001 §8.1/§8.2):
/// overall score plus category scores for one audit, ordered by start time.
/// </summary>
/// <param name="AuditId">Audit reference.</param>
/// <param name="StartedAt">Start timestamp (the trend x-axis).</param>
/// <param name="OverallScore">Overall score (0–100).</param>
/// <param name="Categories">Per-category scores at the same instant.</param>
public sealed record AuditScoreTrendPoint(
    long AuditId,
    DateTimeOffset StartedAt,
    double OverallScore,
    IReadOnlyList<AuditCategoryScore> Categories);

/// <summary>
/// Audit-history read model for one project: every stored audit (retention
/// visibility) newest-last, plus the score trend assembled from the stored
/// per-audit scores. Fully offline.
/// </summary>
/// <param name="ProjectId">Owning project reference.</param>
/// <param name="Entries">Audit rows ordered by start time (oldest first).</param>
/// <param name="ScoreTrend">Audits carrying scores, ordered oldest first.</param>
public sealed record AuditHistoryResult(
    long ProjectId,
    IReadOnlyList<AuditHistoryEntry> Entries,
    IReadOnlyList<AuditScoreTrendPoint> ScoreTrend);
