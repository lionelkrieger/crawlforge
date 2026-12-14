namespace CrawlForge.Contracts.Audit;

/// <summary>
/// Locked wire vocabulary of the saved-segment contract (FS-CRAWL-001 §8.7
/// "Segments"; CR-017; CAP-H-171). Additive contract amendment WP-12-A4
/// (D-060): a segment is a named URL subset that filters every report surface,
/// chart and export. No parent member of any existing contract is changed.
/// </summary>
public static class SegmentWireCatalog
{
    /// <summary>Source kind: the segment carries its own include/exclude rule tree.</summary>
    public const string SourceKindRules = "rules";

    /// <summary>Source kind: the segment was authored from a saved query.</summary>
    public const string SourceKindSavedQuery = "savedquery";

    /// <summary>Every source-kind wire token, in catalog order.</summary>
    public static readonly IReadOnlyList<string> SourceKinds =
        [SourceKindRules, SourceKindSavedQuery];

    /// <summary>
    /// Every segment rule-kind wire token, in engine declaration order. The
    /// tokens are the lowercase enum wire names of
    /// <c>CrawlForge.Audit.Segmentation.SegmentRuleKind</c>; the conformance
    /// suite locks this catalog to the engine enum and the frontend mirror.
    /// </summary>
    public static readonly IReadOnlyList<string> RuleKinds =
        ["pathpattern", "regex", "host", "queryparameter", "pathdepth", "statusclass", "indexable"];

    /// <summary>The saved_views surface key segments persist under (D-060).</summary>
    public const string SavedViewSurface = "segments";

    /// <summary>The saved_views surface key saved queries persist under.</summary>
    public const string SavedQuerySurface = "query-builder";
}

/// <summary>
/// One segment clause on the wire. <see cref="Kind"/> is the lowercase segment
/// rule-kind token of <see cref="SegmentWireCatalog.RuleKinds"/>; an unknown
/// token is rejected by the API's rule-tree validation.
/// </summary>
/// <param name="Kind">Rule-kind wire token.</param>
/// <param name="Value">Clause value (path pattern, regex, host, query parameter, depth, status class or boolean).</param>
/// <param name="Negate">Whether the clause is inverted.</param>
/// <param name="CaseSensitive">Whether matching is case-sensitive.</param>
public sealed record SegmentRuleWire(
    string Kind,
    string Value,
    bool Negate = false,
    bool CaseSensitive = false);

/// <summary>
/// The segment rule tree persisted in <c>saved_views.filter_json</c>: include
/// clauses combine with OR (an empty include list matches every URL) and
/// exclude clauses always win.
/// </summary>
/// <param name="Include">Include clauses.</param>
/// <param name="Exclude">Exclude clauses.</param>
public sealed record SegmentRuleTreeWire(
    IReadOnlyList<SegmentRuleWire> Include,
    IReadOnlyList<SegmentRuleWire> Exclude);

/// <summary>
/// Wire saved segment (REST segments route). The segment definition is a
/// global saved row; <see cref="Count"/> is audit-scoped (the member URL count
/// over the requested audit's URL candidates, 0 when no audit was supplied).
/// </summary>
/// <param name="Id">Segment identifier (the saved_views row id).</param>
/// <param name="Name">User-chosen display name.</param>
/// <param name="SourceKind">Source kind wire token (rules | savedquery).</param>
/// <param name="RuleTree">The persisted include/exclude rule tree.</param>
/// <param name="SavedQueryId">Originating saved-query identifier, when the segment was authored from one.</param>
/// <param name="Count">Member URL count for the requested audit (0 when none).</param>
/// <param name="CreatedAt">Creation timestamp (API-surface metadata sidecar).</param>
/// <param name="UpdatedAt">Last-update timestamp (API-surface metadata sidecar).</param>
public sealed record SegmentWire(
    string Id,
    string Name,
    string SourceKind,
    SegmentRuleTreeWire RuleTree,
    string? SavedQueryId,
    int Count,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>Wire segment creation request.</summary>
/// <param name="Name">Display name.</param>
/// <param name="RuleTree">Segment rule tree (required; the persisted definition).</param>
/// <param name="SavedQueryId">Optional originating saved-query identifier.</param>
public sealed record SegmentCreateRequest(
    string Name,
    SegmentRuleTreeWire? RuleTree = null,
    string? SavedQueryId = null);

/// <summary>Wire segment update request (identifier in body; null members preserve the stored value).</summary>
/// <param name="Id">Segment identifier.</param>
/// <param name="Name">Optional new display name.</param>
/// <param name="RuleTree">Optional replacement rule tree.</param>
/// <param name="SavedQueryId">Optional originating saved-query identifier.</param>
public sealed record SegmentUpdateRequest(
    string Id,
    string? Name = null,
    SegmentRuleTreeWire? RuleTree = null,
    string? SavedQueryId = null);
