using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.Scoring;

/// <summary>
/// One finding participating in a change-detection comparison. Identity is
/// (rule key, canonical URL), matching <see cref="FindingComparisonEntry"/>.
/// </summary>
public sealed record ChangeDetectionFinding(
    string RuleKey,
    AuditCategory Category,
    FindingSeverity Severity,
    string? CanonicalUrl);

/// <summary>
/// Issue trend between two audits (FS-CRAWL-001 §8.2 "Audit comparison"):
/// newly introduced, resolved, and remaining findings. Remaining findings are
/// those whose (rule key, canonical URL) identity exists in BOTH audits — the
/// locked compare wire exposes only new/resolved, so the engine derives the
/// remaining set from the same stored rows.
/// </summary>
public sealed record IssueTrend(
    IReadOnlyList<ChangeDetectionFinding> NewFindings,
    IReadOnlyList<ChangeDetectionFinding> ResolvedFindings,
    IReadOnlyList<ChangeDetectionFinding> RemainingFindings);

/// <summary>
/// One URL whose presence changed between the two audits.
/// </summary>
/// <param name="CanonicalUrl">Canonical URL (identity across audits).</param>
/// <param name="StatusCode">Final HTTP status code, when fetched.</param>
/// <param name="ContentType">Response content type, when fetched.</param>
/// <param name="IsIndexable">Indexability verdict in the owning audit.</param>
public sealed record ContentUrlChange(string CanonicalUrl, int? StatusCode, string? ContentType, bool IsIndexable);

/// <summary>
/// Structural changes between two audits: URLs added and removed. Identity is
/// the canonical URL (URL surrogate keys differ between audits).
/// </summary>
public sealed record StructuralChanges(
    IReadOnlyList<ContentUrlChange> AddedUrls,
    IReadOnlyList<ContentUrlChange> RemovedUrls);

/// <summary>
/// Deteriorating-health signals (FS-CRAWL-001 §8.2 "Audit comparison" /
/// §8.1 score trend): overall score movement, categories whose score fell,
/// and metrics whose movement is adverse. Metric direction is keyed by the
/// stable scoring/waf metric keys; unknown metrics are ignored.
/// </summary>
/// <param name="OverallScoreDelta">Target overall minus base overall, when both exist.</param>
/// <param name="DeterioratingCategories">Categories whose score fell.</param>
/// <param name="WorseningMetrics">Metric deltas that moved adversely.</param>
public sealed record HealthTrend(
    double? OverallScoreDelta,
    IReadOnlyList<AuditCategoryScore> DeterioratingCategories,
    IReadOnlyList<MetricDelta> WorseningMetrics);

/// <summary>
/// Change-detection read model between a base and a target audit of the same
/// project. Fully offline — reads stored findings, URL records, scores, and
/// precomputed aggregates only; no URL is fetched and no content artifact is
/// required. Suppressed findings are excluded, consistent with §7.5.
/// </summary>
public sealed record AuditChangeDetectionResult(
    long BaseAuditId,
    long TargetAuditId,
    IssueTrend Issues,
    StructuralChanges Structural,
    IReadOnlyList<ContentUrlChange> DisappearingContent,
    HealthTrend Health);
