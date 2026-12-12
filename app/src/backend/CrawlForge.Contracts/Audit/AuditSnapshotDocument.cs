namespace CrawlForge.Contracts.Audit;

/// <summary>
/// Additive member names of the frozen audit snapshot document persisted in
/// <c>audits.configuration_snapshot_json</c> (the §9.2 snapshot pattern; added
/// by WP-12-A1, D-041/CR-032). The snapshot is an open JSON object: these
/// members are additive to it, require no schema change, and an absent member
/// preserves the documented baseline. Existing members (the frozen
/// configuration document, <c>enabledCategories</c>, <c>reaudit</c>) are never
/// renamed or repurposed.
/// </summary>
public static class AuditSnapshotDocument
{
    /// <summary>
    /// Marker set when the audit ran without robots rules because no usable
    /// robots.txt was available (§4.4.1 ruling 4: unreachable and no last-good
    /// copy within 30 days). Boolean <c>true</c>; absent means robots rules
    /// were applied normally.
    /// </summary>
    public const string RunWithoutRobotsRules = "runWithoutRobotsRules";

    /// <summary>
    /// List-mode discovery selector from the audit-start wire (§10.2): boolean
    /// <c>true</c> = list-bounded (discovery runs, off-list URLs are skipped),
    /// <c>false</c> = list-only (the baseline), absent = list-only. Persisted in
    /// the existing snapshot column instead of a new audit column.
    /// </summary>
    public const string ListBounded = "listBounded";
}
