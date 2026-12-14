using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.FindingPrioritizer;

/// <summary>
/// Finding prioritisation (FS-CRAWL-001 §7.5 finding suppression and
/// prioritization; CAP-I-194 business importance, CAP-I-196 remediation effort).
/// Computes an impact-weighted priority score, a remediation-effort hint and a
/// priority queue over the audit's findings.
/// </summary>
/// <remarks>
/// <para>
/// The score is impact-weighted: severity weight + business-importance weight +
/// log-scaled reach + confidence, discounted by the remediation effort. Business
/// importance and remediation effort are the typed inputs of §7.5; they are
/// derived from the locked finding evidence (<c>priority</c>,
/// <c>remediationDifficulty</c>) and the affected-URL count, so no locked
/// contract member is added or changed.
/// </para>
/// <para>
/// Deterministic: ties break by severity, affected URL id and rule key; the same
/// inputs always produce the same queue. Thread-safe: no mutable instance state.
/// Pure and offline: consumes stored findings only.
/// </para>
/// </remarks>
public sealed class FindingPriorityScorer
{
    private readonly PrioritizationOptions _options;

    /// <summary>Creates the prioritizer.</summary>
    /// <param name="options">Weights and thresholds; null uses the defaults.</param>
    public FindingPriorityScorer(PrioritizationOptions? options = null)
    {
        _options = options ?? PrioritizationOptions.Default;
    }

    /// <summary>
    /// Scores one finding.
    /// </summary>
    /// <param name="input">Prioritisation input.</param>
    /// <returns>The prioritised finding.</returns>
    public PrioritizedFinding Score(PrioritizationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var finding = input.Finding;
        var impact = ComputeImpact(input);
        var effortDiscount = 1.0 - ((int)input.RemediationEffort * _options.EffortPenalty);
        var priority = Math.Max(0, impact * Math.Max(0, effortDiscount));
        // The band reflects urgency (impact); the effort discount only reorders
        // within a band so a high-impact fix is never silently deferred.
        var band = BandFor(impact);
        var hint = EffortHint(input.RemediationEffort, input.AffectedUrlCount);

        return new PrioritizedFinding(
            finding.RuleKey,
            finding.Category,
            finding.Severity,
            finding.UrlId,
            Math.Round(input.BusinessImportance, 3),
            input.RemediationEffort,
            Math.Round(impact, 3),
            Math.Round(priority, 3),
            band,
            input.AffectedUrlCount,
            Math.Round(input.Confidence, 3),
            hint,
            finding.IsSuppressed);
    }

    /// <summary>
    /// Scores several findings.
    /// </summary>
    /// <param name="inputs">Prioritisation inputs.</param>
    /// <returns>Prioritised findings in input order.</returns>
    public IReadOnlyList<PrioritizedFinding> ScoreMany(IEnumerable<PrioritizationInput> inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        return inputs.Select(Score).ToArray();
    }

    /// <summary>
    /// Builds the remediation queue: prioritised findings ordered best first,
    /// suppressed findings excluded (§7.5 "suppressed findings are excluded from
    /// default counts and from scoring").
    /// </summary>
    /// <param name="findings">Scored findings.</param>
    /// <returns>The queue with 1-based ranks and the excluded suppressed count.</returns>
    public FindingPriorityQueue Rank(IEnumerable<PrioritizedFinding> findings)
    {
        ArgumentNullException.ThrowIfNull(findings);

        var suppressed = findings.Count(f => f.Suppressed);
        var ranked = findings
            .Where(f => !f.Suppressed)
            .OrderByDescending(f => f.PriorityScore)
            .ThenBy(f => (int)f.Severity)
            .ThenBy(f => f.UrlId ?? long.MaxValue)
            .ThenBy(f => f.RuleKey, StringComparer.Ordinal)
            .ToArray();

        var entries = new List<PriorityQueueEntry>(ranked.Length);
        for (var i = 0; i < ranked.Length; i++)
        {
            var finding = ranked[i];
            entries.Add(new PriorityQueueEntry(
                i + 1,
                finding.RuleKey,
                finding.AffectedUrlCount,
                finding.PriorityScore,
                finding.Band,
                finding.FixEffortHint));
        }

        return new FindingPriorityQueue(entries, suppressed);
    }

    /// <summary>
    /// Maps a remediation-difficulty token (the §7.5 evidence value: low, medium,
    /// high) to an effort estimate. Unknown tokens map to medium.
    /// </summary>
    /// <param name="difficulty">Difficulty token; null when absent.</param>
    /// <returns>The effort estimate.</returns>
    public static RemediationEffort EffortFromDifficulty(string? difficulty) => difficulty switch
    {
        "trivial" => RemediationEffort.Trivial,
        "low" => RemediationEffort.Low,
        "medium" => RemediationEffort.Medium,
        "high" => RemediationEffort.High,
        _ => RemediationEffort.Medium,
    };

    /// <summary>
    /// Builds a human-readable fix-effort hint (§7.5 remediation guidance).
    /// </summary>
    /// <param name="effort">Effort estimate.</param>
    /// <param name="affectedUrlCount">Distinct affected URLs.</param>
    /// <returns>The hint.</returns>
    public static string EffortHint(RemediationEffort effort, int affectedUrlCount)
    {
        var scope = affectedUrlCount switch
        {
            0 => "site-wide",
            1 => "1 page",
            _ => affectedUrlCount + " pages",
        };

        var action = effort switch
        {
            RemediationEffort.Trivial => "one-line template fix",
            RemediationEffort.Low => "localized template/content fix",
            RemediationEffort.Medium => "template or component change",
            _ => "structural or multi-template change",
        };

        return $"{effort} effort: {action} across {scope}.";
    }

    private double ComputeImpact(PrioritizationInput input)
    {
        var severity = _options.Weight(input.Finding.Severity);
        var importance = Math.Clamp(input.BusinessImportance, 0, 100) * _options.ImportanceWeight;
        var reach = input.AffectedUrlCount <= 0 ? 0 : Math.Log10(input.AffectedUrlCount + 1) * _options.ReachWeight;
        var confidence = Math.Clamp(input.Confidence, 0, 1) * _options.ConfidenceWeight;
        return Math.Min(100, severity + importance + reach + confidence);
    }

    private PriorityBand BandFor(double score)
    {
        if (score >= _options.CriticalThreshold)
        {
            return PriorityBand.Critical;
        }

        if (score >= _options.HighThreshold)
        {
            return PriorityBand.High;
        }

        if (score >= _options.MediumThreshold)
        {
            return PriorityBand.Medium;
        }

        return score >= _options.LowThreshold ? PriorityBand.Low : PriorityBand.Deferred;
    }
}
