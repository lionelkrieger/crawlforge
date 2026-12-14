using System.Text.Json;
using System.Text.Json.Serialization;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.Templates;

/// <summary>
/// Stable keys of the template-identification family (FS-CRAWL-001 §7.20;
/// CAP-E-128 template identification, CAP-I-197 template-level issue grouping,
/// CAP-B2-080 structured-data errors grouped by template/entity type,
/// CAP-C-099 performance results at template level). Rule keys are open strings
/// (FS-CRAWL-002 §1.4 rule 3); these are additive keys owned by this family.
/// </summary>
public static class TemplateRuleKeys
{
    /// <summary>
    /// Notice annotation carrying the per-URL template assignment
    /// (<c>templateKey</c>, <c>templateName</c>, <c>signature</c>).
    /// </summary>
    public const string Assignment = "template.assignment";

    /// <summary>
    /// Site-wide finding grouping a rule key's findings by template so a problem
    /// shared by a template is reported once with its affected URLs (§7.20).
    /// </summary>
    public const string TemplateIssueGroup = "template.issue-group";

    /// <summary>
    /// Site-wide finding grouping structured-data errors by template and entity
    /// type (CAP-B2-080; §7.13 errors use a structured taxonomy).
    /// </summary>
    public const string StructuredDataErrorGroup = "template.structured-data-errors";

    /// <summary>
    /// Notice annotation carrying template-level performance aggregates
    /// (CAP-C-099).
    /// </summary>
    public const string TemplatePerformance = "template.performance";
}

/// <summary>
/// One HTML URL's structural fingerprint plus its URL path pattern
/// (FS-CRAWL-001 §7.20: "grouping URLs on structural similarity of the document
/// (a DOM structure signature) together with URL path patterns"). The concrete
/// similarity technique is an implementation choice; this is the input record.
/// </summary>
/// <param name="UrlId">URL record reference.</param>
/// <param name="Url">Canonical URL.</param>
/// <param name="Signature">Canonical DOM structure signature (see <see cref="DomStructureSignatureBuilder"/>).</param>
/// <param name="PathPattern">URL path pattern with literals preserved and
/// variable segments collapsed to <c>*</c> (see <see cref="UrlPathPattern"/>).</param>
/// <param name="PathDepth">Number of non-empty path segments.</param>
/// <param name="HasQuery">Whether the URL carries a query string.</param>
/// <param name="QueryParameterNames">Distinct query parameter names, ordinal sorted.</param>
public sealed record TemplateFingerprintInput(
    long UrlId,
    string Url,
    string Signature,
    string PathPattern,
    int PathDepth,
    bool HasQuery,
    IReadOnlyList<string> QueryParameterNames);

/// <summary>
/// Canonical DOM structure signature produced by
/// <see cref="DomStructureSignatureBuilder.Compute"/> and serialized camelCase into
/// template rows. It captures the page's STRUCTURE only — tag outline, depth,
/// class/id vocabulary — never text, so two renders of the same template hash
/// identically and re-audits are stable by construction (§7.20, §9.6).
/// </summary>
/// <param name="TagOutline">Canonical tag outline, e.g. <c>html&gt;body&gt;div&lt;main</c>.</param>
/// <param name="Depth">Maximum element depth.</param>
/// <param name="ElementCount">Number of element nodes visited (bounded).</param>
/// <param name="ClassVocabularyHash">SHA-256 (hex, first 16 chars) of the sorted class vocabulary.</param>
/// <param name="IdVocabularyHash">SHA-256 (hex, first 16 chars) of the sorted id vocabulary.</param>
/// <param name="StructureHash">SHA-256 (hex, first 16 chars) of the canonical structure string.</param>
/// <param name="TagCounts">Element count per tag name, ordinal by tag.</param>
public sealed record DomStructureSignature(
    string TagOutline,
    int Depth,
    int ElementCount,
    string ClassVocabularyHash,
    string IdVocabularyHash,
    string StructureHash,
    IReadOnlyDictionary<string, int> TagCounts);

/// <summary>
/// One URL's assignment to a template.
/// </summary>
/// <param name="UrlId">URL record reference.</param>
/// <param name="Url">Canonical URL.</param>
/// <param name="TemplateKey">Stable template key (dominant URL path pattern).</param>
/// <param name="TemplateName">Display name; the dominant URL pattern unless the
/// user renamed the template (§7.20).</param>
/// <param name="Signature">Structural signature that produced the assignment.</param>
public sealed record TemplateAssignment(
    long UrlId,
    string Url,
    string TemplateKey,
    string TemplateName,
    string Signature);

/// <summary>
/// A template group: every HTML URL whose structural signature and URL path
/// pattern agree (§7.20). <see cref="TemplateKey"/> is the dominant URL path
/// pattern; <see cref="TemplateName"/> is user-renameable and defaults to it.
/// </summary>
/// <param name="TemplateKey">Stable template key (dominant URL path pattern).</param>
/// <param name="TemplateName">Display name (dominant pattern, or the user's rename).</param>
/// <param name="MemberCount">Number of member URLs.</param>
/// <param name="Members">Member URLs ordered by URL id.</param>
/// <param name="DominantPathPatterns">Path patterns present, descending by member count then ordinal.</param>
/// <param name="SignatureHashes">Distinct structural signature hashes present, ordinal.</param>
/// <param name="Renamed">Whether the user renamed this template.</param>
public sealed record TemplateGroup(
    string TemplateKey,
    string TemplateName,
    int MemberCount,
    IReadOnlyList<TemplateGroupMember> Members,
    IReadOnlyList<string> DominantPathPatterns,
    IReadOnlyList<string> SignatureHashes,
    bool Renamed);

/// <summary>
/// One member URL of a template group.
/// </summary>
/// <param name="UrlId">URL record reference.</param>
/// <param name="Url">Canonical URL.</param>
/// <param name="PathPattern">URL path pattern.</param>
public sealed record TemplateGroupMember(long UrlId, string Url, string PathPattern);

/// <summary>
/// Template-level issue aggregation (§7.20, CAP-I-197): a rule key's findings
/// grouped by template so a shared problem is reported once with its affected
/// URLs.
/// </summary>
/// <param name="TemplateKey">Owning template key.</param>
/// <param name="TemplateName">Display name of the template.</param>
/// <param name="RuleKey">Rule key whose findings are grouped.</param>
/// <param name="Category">Taxonomy category of the rule.</param>
/// <param name="Severity">Severity carried by the rule definition (or the
/// strongest severity observed when the definition is unknown).</param>
/// <param name="AffectedUrlCount">Number of distinct affected URLs.</param>
/// <param name="FindingCount">Number of findings grouped.</param>
/// <param name="AffectedUrls">Affected URLs ordered by URL id (bounded by
/// <see cref="TemplateAggregationOptions.MaxAffectedUrls"/>).</param>
public sealed record TemplateIssueGroup(
    string TemplateKey,
    string TemplateName,
    string RuleKey,
    AuditCategory Category,
    FindingSeverity Severity,
    int AffectedUrlCount,
    int FindingCount,
    IReadOnlyList<TemplateIssueUrl> AffectedUrls);

/// <summary>
/// One affected URL inside a template issue group.
/// </summary>
/// <param name="UrlId">URL record reference.</param>
/// <param name="Url">Canonical URL.</param>
public sealed record TemplateIssueUrl(long UrlId, string Url);

/// <summary>
/// Structured-data error grouped by template and entity type (CAP-B2-080;
/// §7.13 structured error taxonomy).
/// </summary>
/// <param name="TemplateKey">Owning template key.</param>
/// <param name="TemplateName">Display name of the template.</param>
/// <param name="EntityType">Structured-data entity/type name (for example <c>Product</c>).</param>
/// <param name="ErrorKind">Structured error kind (missing type, invalid value,
/// missing required field, malformed block).</param>
/// <param name="AffectedUrlCount">Number of distinct affected URLs.</param>
/// <param name="BlockCount">Number of structured-data blocks with this error.</param>
public sealed record StructuredDataErrorGroup(
    string TemplateKey,
    string TemplateName,
    string EntityType,
    string ErrorKind,
    int AffectedUrlCount,
    int BlockCount);

/// <summary>
/// One structured-data error observation supplied to
/// <see cref="TemplateAggregator.AggregateStructuredDataErrorsAsync"/>.
/// </summary>
/// <param name="TemplateKey">Template key the block belongs to.</param>
/// <param name="UrlId">URL record reference.</param>
/// <param name="EntityType">Entity/type name.</param>
/// <param name="ErrorKind">Structured error kind.</param>
public sealed record StructuredDataErrorFact(
    string TemplateKey,
    long UrlId,
    string EntityType,
    string ErrorKind);

/// <summary>
/// Template-level performance aggregate (CAP-C-099): one metric key's values
/// over a template's pages.
/// </summary>
/// <param name="TemplateKey">Owning template key.</param>
/// <param name="TemplateName">Display name of the template.</param>
/// <param name="MetricKey">Stable metric key.</param>
/// <param name="SampleCount">Number of page samples aggregated.</param>
/// <param name="Average">Arithmetic mean.</param>
/// <param name="Minimum">Minimum sample.</param>
/// <param name="Maximum">Maximum sample.</param>
/// <param name="Median">Median sample.</param>
/// <param name="WorstUrlId">URL id carrying <see cref="Maximum"/>; null when no samples.</param>
/// <param name="WorstUrl">URL carrying <see cref="Maximum"/>; null when no samples.</param>
public sealed record TemplateMetricAggregate(
    string TemplateKey,
    string TemplateName,
    string MetricKey,
    int SampleCount,
    double Average,
    double Minimum,
    double Maximum,
    double Median,
    long? WorstUrlId,
    string? WorstUrl);

/// <summary>
/// One page's sample value for a template-level performance metric.
/// </summary>
/// <param name="TemplateKey">Template key the page belongs to.</param>
/// <param name="UrlId">URL record reference.</param>
/// <param name="Url">Canonical URL.</param>
/// <param name="MetricKey">Stable metric key.</param>
/// <param name="Value">Sample value.</param>
public sealed record TemplateMetricSample(
    string TemplateKey,
    long UrlId,
    string Url,
    string MetricKey,
    double Value);

/// <summary>
/// A finding as consumed by template aggregation: the affected URL (null for a
/// site-wide finding), the rule key, and its severity/category.
/// </summary>
/// <param name="RuleKey">Stable rule key.</param>
/// <param name="Category">Taxonomy category.</param>
/// <param name="Severity">Finding severity.</param>
/// <param name="UrlId">Affected URL; null for site-wide findings.</param>
/// <param name="Url">Affected URL string; null when unknown.</param>
public sealed record TemplateIssueFact(
    string RuleKey,
    AuditCategory Category,
    FindingSeverity Severity,
    long? UrlId,
    string? Url);

/// <summary>
/// Template-identification options (FS-CRAWL-001 §7.20). Defaults preserve the
/// specified grouping principle; no field is required.
/// </summary>
/// <param name="MinGroupSize">Minimum distinct member count for a template group
/// to be reported (default 2; a singleton is still assigned a template key but
/// is not reported as a shared group).</param>
/// <param name="MinPatternSupport">Minimum distinct members sharing a path
/// pattern before the pattern becomes a template key (default 2).</param>
/// <param name="Renames">User renames keyed by template key (§7.20 "can be
/// renamed by the user"); null leaves dominant-pattern names.</param>
public sealed record TemplateIdentificationOptions(
    int MinGroupSize = 2,
    int MinPatternSupport = 2,
    IReadOnlyDictionary<string, string>? Renames = null)
{
    /// <summary>Default options (the §7.20 grouping principle).</summary>
    public static TemplateIdentificationOptions Default { get; } = new();
}

/// <summary>
/// Template-aggregation bounds (scale invariance, §7.6).
/// </summary>
/// <param name="MaxAffectedUrls">Bound on affected URLs listed per template issue
/// group; the full count always rides <see cref="TemplateIssueGroup.AffectedUrlCount"/>.</param>
/// <param name="MaxIssueGroups">Bound on template issue groups emitted per pass.</param>
/// <param name="MaxStructuredDataGroups">Bound on structured-data error groups emitted per pass.</param>
/// <param name="MaxMetricSamples">Bound on metric samples held per (template, metric) key.</param>
public sealed record TemplateAggregationOptions(
    int MaxAffectedUrls = 200,
    int MaxIssueGroups = 5000,
    int MaxStructuredDataGroups = 2000,
    int MaxMetricSamples = 10000)
{
    /// <summary>Default bounds.</summary>
    public static TemplateAggregationOptions Default { get; } = new();
}

/// <summary>
/// JSON helpers shared by the template family. camelCase, deterministic, and
/// tolerant of malformed evidence (never throws into an audit).
/// </summary>
public static class TemplateJson
{
    /// <summary>camelCase serializer options used for every template payload.</summary>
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
