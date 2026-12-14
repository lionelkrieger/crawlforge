using System.Text.Json;
using System.Text.Json.Serialization;

namespace CrawlForge.Audit.Segmentation;

/// <summary>
/// Stable keys of the segmentation family (FS-CRAWL-001 §8.7 "Segments: a saved
/// query can be applied as a named segment, a URL subset that filters every
/// report surface, chart and export; segment counts are shown on the dashboard";
/// CR-017; CAP-H-171). Keys are open strings (FS-CRAWL-002 §1.4 rule 3).
/// </summary>
public static class SegmentRuleKeys
{
    /// <summary>
    /// Notice annotation carrying a URL's segment membership
    /// (<c>segmentKey</c>, <c>segmentName</c>).
    /// </summary>
    public const string Membership = "segment.membership";

    /// <summary>
    /// Site-wide finding carrying a segment's aggregate counts.
    /// </summary>
    public const string SegmentSummary = "segment.summary";
}

/// <summary>
/// The kind of a segment rule (FS-CRAWL-001 §8.7: a saved query composes
/// filter rules; CR-017 segments are named URL subsets).
/// </summary>
public enum SegmentRuleKind
{
    /// <summary>URL path pattern; <c>*</c> matches any run of characters.</summary>
    PathPattern = 0,

    /// <summary>Regular expression over the canonical URL.</summary>
    Regex = 1,

    /// <summary>Host equals (case-insensitive).</summary>
    Host = 2,

    /// <summary>Query parameter presence and optional value equality.</summary>
    QueryParameter = 3,

    /// <summary>URL path depth equals a number.</summary>
    PathDepth = 4,

    /// <summary>Status class equals a crawl outcome.</summary>
    StatusClass = 5,

    /// <summary>Indexability verdict (true/false).</summary>
    Indexable = 6,
}

/// <summary>
/// One segment rule (a saved-query clause). The value's meaning depends on
/// <see cref="Kind"/>; <see cref="Negate"/> inverts the clause. Syntax is
/// validated at configuration time and invalid rules are reported as local
/// diagnostics rather than failing the audit (§7.9 bound philosophy).
/// </summary>
/// <param name="Kind">Rule kind.</param>
/// <param name="Value">
/// Clause value: a path pattern (<c>/pages/*</c>), a regular expression, a host,
/// a query parameter name (<c>utm_source</c>) optionally <c>name=value</c>, a
/// depth number, a status-class name, or a boolean.
/// </param>
/// <param name="Negate">Whether the clause is inverted.</param>
/// <param name="CaseSensitive">Whether matching is case-sensitive (default false).</param>
public sealed record SegmentRule(
    SegmentRuleKind Kind,
    string Value,
    bool Negate = false,
    bool CaseSensitive = false);

/// <summary>
/// A saved segment: a named URL subset that filters every report surface, chart
/// and export (§8.7). Include clauses combine with OR within the list; exclude
/// clauses always win (§4.2 exclude-wins convention applied to segments).
/// </summary>
/// <param name="Key">Stable segment key (REST delete/save route).</param>
/// <param name="Name">User-chosen display name.</param>
/// <param name="Include">Include clauses; an empty list matches every URL.</param>
/// <param name="Exclude">Exclude clauses; applied after include, exclude wins.</param>
public sealed record SegmentDefinition(
    string Key,
    string Name,
    IReadOnlyList<SegmentRule> Include,
    IReadOnlyList<SegmentRule> Exclude);

/// <summary>
/// A URL evaluated against a segment.
/// </summary>
/// <param name="UrlId">URL record reference.</param>
/// <param name="Url">Canonical URL.</param>
/// <param name="Host">Host of the URL.</param>
/// <param name="Path">Path of the URL.</param>
/// <param name="Depth">Non-empty path segment count.</param>
/// <param name="QueryParameterNames">Distinct query parameter names.</param>
/// <param name="QueryParameters">Query parameters with values.</param>
/// <param name="StatusClass">Crawl outcome class name.</param>
/// <param name="IsIndexable">Computed indexability verdict.</param>
public sealed record SegmentCandidate(
    long UrlId,
    string Url,
    string Host,
    string Path,
    int Depth,
    IReadOnlyList<string> QueryParameterNames,
    IReadOnlyDictionary<string, string> QueryParameters,
    string StatusClass,
    bool IsIndexable);

/// <summary>
/// Segment membership verdict for one URL.
/// </summary>
/// <param name="UrlId">URL record reference.</param>
/// <param name="Url">Canonical URL.</param>
/// <param name="SegmentKey">Evaluated segment key.</param>
/// <param name="Included">Whether the URL is a member.</param>
/// <param name="MatchedInclude">Include clauses that matched.</param>
/// <param name="MatchedExclude">Exclude clauses that matched (exclude wins).</param>
public sealed record SegmentMatch(
    long UrlId,
    string Url,
    string SegmentKey,
    bool Included,
    IReadOnlyList<string> MatchedInclude,
    IReadOnlyList<string> MatchedExclude);

/// <summary>
/// Aggregate counts for one segment (§8.7: "segment counts are shown on the
/// dashboard").
/// </summary>
/// <param name="SegmentKey">Segment key.</param>
/// <param name="SegmentName">Display name.</param>
/// <param name="MatchedUrlCount">Number of member URLs.</param>
/// <param name="IndexableUrlCount">Member URLs that are indexable.</param>
/// <param name="ErrorCount">Error findings on member URLs.</param>
/// <param name="WarningCount">Warning findings on member URLs.</param>
/// <param name="NoticeCount">Notice findings on member URLs.</param>
/// <param name="TemplateCounts">Member count per template key, ordinal by key.</param>
public sealed record SegmentAggregate(
    string SegmentKey,
    string SegmentName,
    int MatchedUrlCount,
    int IndexableUrlCount,
    int ErrorCount,
    int WarningCount,
    int NoticeCount,
    IReadOnlyDictionary<string, int> TemplateCounts);

/// <summary>
/// Per-URL finding tally consumed by <see cref="SegmentEvaluator.Aggregate"/>.
/// </summary>
/// <param name="Errors">Error-severity finding count.</param>
/// <param name="Warnings">Warning-severity finding count.</param>
/// <param name="Notices">Notice-severity finding count.</param>
public sealed record FindingTally(int Errors, int Warnings, int Notices);

/// <summary>
/// Segment-evaluation options.
/// </summary>
/// <param name="MaxEvaluatedUrls">Bound on URLs evaluated per segment (scale invariance).</param>
/// <param name="MaxMatchedUrls">Bound on member URLs listed per aggregate.</param>
public sealed record SegmentOptions(int MaxEvaluatedUrls = 100_000, int MaxMatchedUrls = 10_000)
{
    /// <summary>Default options.</summary>
    public static SegmentOptions Default { get; } = new();
}

/// <summary>
/// JSON helpers for the segmentation family. camelCase, deterministic, tolerant.
/// </summary>
public static class SegmentJson
{
    /// <summary>camelCase serializer options used for every segment payload.</summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Serializes a payload to camelCase JSON.</summary>
    /// <param name="payload">Payload to serialize.</param>
    /// <returns>The JSON text.</returns>
    public static string Serialize(object payload) => JsonSerializer.Serialize(payload, Options);
}
