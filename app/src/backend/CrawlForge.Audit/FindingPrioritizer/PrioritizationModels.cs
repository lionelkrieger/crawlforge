using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.FindingPrioritizer;

/// <summary>
/// Stable keys of the finding-prioritisation family (FS-CRAWL-001 §7.5 finding
/// suppression and prioritization: "Each rule may also carry a local
/// priority/importance ranking independent of severity, used to order remediation
/// lists"; CAP-I-194 business importance, CAP-I-196 remediation effort).
/// </summary>
public static class PrioritizationRuleKeys
{
    /// <summary>
    /// Site-wide finding carrying a template's prioritised remediation queue
    /// (§8.2 issue explorer ordering).
    /// </summary>
    public const string PriorityQueue = "priorities.remediation-queue";
}

/// <summary>
/// Priority band of a remediation queue entry (§7.5 "used to order remediation
/// lists").
/// </summary>
public enum PriorityBand
{
    /// <summary>Fix first.</summary>
    Critical = 0,

    /// <summary>High.</summary>
    High = 1,

    /// <summary>Medium.</summary>
    Medium = 2,

    /// <summary>Low.</summary>
    Low = 3,

    /// <summary>Deferred.</summary>
    Deferred = 4,
}

/// <summary>
/// Remediation-effort vocabulary (§7.5 "optional remediation difficulty
/// indicator (effort estimate), independent of severity and priority").
/// </summary>
public enum RemediationEffort
{
    /// <summary>Trivial, localized change.</summary>
    Trivial = 0,

    /// <summary>Low effort.</summary>
    Low = 1,

    /// <summary>Medium effort.</summary>
    Medium = 2,

    /// <summary>High effort.</summary>
    High = 3,
}

/// <summary>
/// Scoring weights and thresholds (§7.5). Defaults encode the specified
/// principle — impact-weighted scoring with an effort discount — and are locally
/// configurable.
/// </summary>
/// <param name="SeverityWeights">Impact weight per severity (default Error 100,
/// Warning 60, Notice 25, Pass 0).</param>
/// <param name="ImportanceWeight">Weight of the rule's local priority/importance ranking.</param>
/// <param name="ReachWeight">Weight of the affected-URL reach (log-scaled).</param>
/// <param name="ConfidenceWeight">Weight of the rule confidence (0–1).</param>
/// <param name="EffortPenalty">Fraction of impact removed per effort step (0–1).</param>
/// <param name="CriticalThreshold">Score at or above which the band is Critical.</param>
/// <param name="HighThreshold">Score at or above which the band is High.</param>
/// <param name="MediumThreshold">Score at or above which the band is Medium.</param>
/// <param name="LowThreshold">Score at or above which the band is Low.</param>
public sealed record PrioritizationOptions(
    IReadOnlyDictionary<FindingSeverity, double>? SeverityWeights = null,
    double ImportanceWeight = 2.0,
    double ReachWeight = 10.0,
    double ConfidenceWeight = 10.0,
    double EffortPenalty = 0.15,
    double CriticalThreshold = 90,
    double HighThreshold = 70,
    double MediumThreshold = 45,
    double LowThreshold = 20)
{
    /// <summary>Default weights.</summary>
    public static PrioritizationOptions Default { get; } = new();

    /// <summary>Impact weight of a severity under these options.</summary>
    /// <param name="severity">Finding severity.</param>
    /// <returns>The weight.</returns>
    public double Weight(FindingSeverity severity) =>
        SeverityWeights is not null && SeverityWeights.TryGetValue(severity, out var weight)
            ? weight
            : severity switch
            {
                FindingSeverity.Error => 100,
                FindingSeverity.Warning => 60,
                FindingSeverity.Notice => 25,
                _ => 0,
            };
}

/// <summary>
/// One prioritised finding (§7.5).
/// </summary>
/// <param name="RuleKey">Stable rule key.</param>
/// <param name="Category">Taxonomy category.</param>
/// <param name="Severity">Finding severity.</param>
/// <param name="UrlId">Affected URL; null for site-wide.</param>
/// <param name="BusinessImportance">The rule's local priority/importance
/// ranking (0–100).</param>
/// <param name="RemediationEffort">Effort estimate.</param>
/// <param name="ImpactScore">Severity/reach/confidence-weighted impact (0–100).</param>
/// <param name="PriorityScore">Impact after the effort discount (0–100).</param>
/// <param name="Band">Priority band.</param>
/// <param name="AffectedUrlCount">Distinct affected URLs.</param>
/// <param name="Confidence">Rule confidence (0–1).</param>
/// <param name="FixEffortHint">Human-readable fix-effort hint.</param>
/// <param name="Suppressed">Whether a project suppression covers the finding.</param>
public sealed record PrioritizedFinding(
    string RuleKey,
    AuditCategory Category,
    FindingSeverity Severity,
    long? UrlId,
    double BusinessImportance,
    RemediationEffort RemediationEffort,
    double ImpactScore,
    double PriorityScore,
    PriorityBand Band,
    int AffectedUrlCount,
    double Confidence,
    string FixEffortHint,
    bool Suppressed);

/// <summary>
/// One remediation-queue entry (§8.2 issue explorer ordering).
/// </summary>
/// <param name="Rank">1-based position in the queue.</param>
/// <param name="RuleKey">Stable rule key.</param>
/// <param name="AffectedUrlCount">Distinct affected URLs.</param>
/// <param name="PriorityScore">Impact after the effort discount.</param>
/// <param name="Band">Priority band.</param>
/// <param name="FixEffortHint">Human-readable fix-effort hint.</param>
public sealed record PriorityQueueEntry(
    int Rank,
    string RuleKey,
    int AffectedUrlCount,
    double PriorityScore,
    PriorityBand Band,
    string FixEffortHint);

/// <summary>
/// A prioritized remediation queue for one audit or template (§7.5).
/// </summary>
/// <param name="Entries">Queue entries, best first.</param>
/// <param name="SuppressedCount">Suppressed findings excluded from the queue.</param>
public sealed record FindingPriorityQueue(
    IReadOnlyList<PriorityQueueEntry> Entries,
    int SuppressedCount);

/// <summary>
/// Extension over the locked <see cref="FindingDto"/> carrying the prioritisation
/// inputs resolved from the rule catalog and finding evidence. The locked finding
/// contract is unchanged: business importance and remediation effort remain
/// derived, filterable inputs (§7.5), not new wire members.
/// </summary>
/// <param name="Finding">The locked finding.</param>
/// <param name="BusinessImportance">Local importance ranking (0–100).</param>
/// <param name="RemediationEffort">Effort estimate.</param>
/// <param name="AffectedUrlCount">Distinct affected URLs.</param>
/// <param name="Confidence">Rule confidence (0–1).</param>
public sealed record PrioritizationInput(
    FindingDto Finding,
    double BusinessImportance,
    RemediationEffort RemediationEffort,
    int AffectedUrlCount,
    double Confidence = 1.0);
