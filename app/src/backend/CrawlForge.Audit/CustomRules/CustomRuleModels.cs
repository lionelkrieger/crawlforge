using System.Text.Json;
using System.Text.Json.Serialization;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.CustomRules;

/// <summary>
/// Stable keys of the custom-issue-rule family (FS-CRAWL-001 §7.5 finding model
/// and §7.6 rule execution architecture: "Rules are declarative conditions over
/// the element inventory and aggregate views; a generic evaluator applies them.
/// Adding a rule is a data change, not an engine change"; CAP-H-172 custom issue
/// rules). Rule keys are open strings (FS-CRAWL-002 §1.4 rule 3).
/// </summary>
public static class CustomRuleKeys
{
    /// <summary>
    /// Prefix for user-defined rule keys. A custom rule's key is
    /// <c>custom.</c> + the user-supplied key, so user rules never collide with
    /// the product taxonomy.
    /// </summary>
    public const string Prefix = "custom.";

    /// <summary>
    /// Builds the stable rule key for a user-defined key.
    /// </summary>
    /// <param name="key">User-supplied key (any non-empty text).</param>
    /// <returns>The prefixed rule key.</returns>
    public static string For(string key) => Prefix + key;
}

/// <summary>
/// The field a custom rule condition reads. Fields are an open vocabulary; the
/// evaluator resolves each against the page context and the element inventory
/// (§7.6 declarative conditions over the element inventory and aggregate views).
/// </summary>
public enum CustomRuleField
{
    /// <summary>Canonical URL.</summary>
    Url = 0,

    /// <summary>Host of the URL.</summary>
    Host = 1,

    /// <summary>URL path.</summary>
    Path = 2,

    /// <summary>URL path depth (non-empty segments).</summary>
    PathDepth = 3,

    /// <summary>Document title.</summary>
    Title = 4,

    /// <summary>Meta description.</summary>
    MetaDescription = 5,

    /// <summary>Meta robots directive.</summary>
    MetaRobots = 6,

    /// <summary>Canonical link target.</summary>
    Canonical = 7,

    /// <summary>Declared page language.</summary>
    Language = 8,

    /// <summary>Visible word count.</summary>
    WordCount = 9,

    /// <summary>Flesch reading-ease score.</summary>
    ReadingEase = 10,

    /// <summary>Structured-data error count on the page.</summary>
    StructuredDataErrorCount = 11,

    /// <summary>Element inventory group instance count (for example <c>images</c>).</summary>
    ElementCount = 12,

    /// <summary>Assigned template key.</summary>
    TemplateKey = 13,

    /// <summary>Assigned template name.</summary>
    TemplateName = 14,

    /// <summary>Segment membership (true when the URL belongs to the named segment).</summary>
    SegmentMembership = 15,

    /// <summary>Indexability verdict.</summary>
    Indexable = 16,

    /// <summary>Response size in bytes.</summary>
    ResponseSizeBytes = 17,

    /// <summary>Final status code.</summary>
    StatusCode = 18,
}

/// <summary>
/// Comparison operators for custom rule conditions (§8.7 query-builder operator
/// family: contains, starts/ends-with, equals, in-set, between, regex, numeric).
/// </summary>
public enum CustomRuleOperator
{
    /// <summary>Text contains (case-insensitive by default).</summary>
    Contains = 0,

    /// <summary>Text starts with.</summary>
    StartsWith = 1,

    /// <summary>Text ends with.</summary>
    EndsWith = 2,

    /// <summary>Text equals.</summary>
    Equals = 3,

    /// <summary>Text is one of a comma-separated set.</summary>
    InSet = 4,

    /// <summary>Text matches a regular expression.</summary>
    Regex = 5,

    /// <summary>Number is greater than.</summary>
    GreaterThan = 6,

    /// <summary>Number is greater than or equal to.</summary>
    GreaterThanOrEqual = 7,

    /// <summary>Number is less than.</summary>
    LessThan = 8,

    /// <summary>Number is less than or equal to.</summary>
    LessThanOrEqual = 9,

    /// <summary>Number is between two bounds (inclusive).</summary>
    Between = 10,

    /// <summary>Field is present and non-empty.</summary>
    Present = 11,

    /// <summary>Field is absent or empty.</summary>
    Absent = 12,
}

/// <summary>
/// One declarative match condition (§7.6). <paramref name="Value"/> is the
/// right-hand operand; <paramref name="SecondValue"/> is the upper bound for
/// <see cref="CustomRuleOperator.Between"/>.
/// </summary>
/// <param name="Field">Field to read.</param>
/// <param name="Operator">Comparison operator.</param>
/// <param name="Value">Operand; comma-separated for <see cref="CustomRuleOperator.InSet"/>.</param>
/// <param name="SecondValue">Upper bound for <see cref="CustomRuleOperator.Between"/>.</param>
/// <param name="CaseSensitive">Whether text comparison is case-sensitive (default false).</param>
public sealed record CustomRuleCondition(
    CustomRuleField Field,
    CustomRuleOperator Operator,
    string? Value = null,
    string? SecondValue = null,
    bool CaseSensitive = false);

/// <summary>
/// How a custom rule's conditions combine.
/// </summary>
public enum CustomRuleMatchMode
{
    /// <summary>Every condition must match (AND).</summary>
    All = 0,

    /// <summary>Any condition may match (OR).</summary>
    Any = 1,
}

/// <summary>
/// Where a custom rule applies.
/// </summary>
public enum CustomRuleScope
{
    /// <summary>Per-URL rule evaluated by the rule host during the page pass (§7.2 step 4).</summary>
    Page = 0,

    /// <summary>Site-wide rule evaluated by the site pass over the audit's indexed views (§7.2 step 5, §7.6).</summary>
    Site = 1,
}

/// <summary>
/// One user-defined custom issue rule (CAP-H-172). A rule is data: adding one
/// is a configuration change, not an engine change (§7.6).
/// </summary>
/// <param name="Key">User-supplied stable key; the rule key is <see cref="CustomRuleKeys.Prefix"/> + key.</param>
/// <param name="Name">Display name.</param>
/// <param name="Conditions">Match conditions.</param>
/// <param name="MatchMode">How conditions combine.</param>
/// <param name="Severity">Severity assigned to produced findings.</param>
/// <param name="Category">Taxonomy category of produced findings.</param>
/// <param name="Scope">Page or site scope.</param>
/// <param name="RecommendationKey">Optional remediation guidance key.</param>
/// <param name="Enabled">Whether the rule is active.</param>
public sealed record CustomIssueRule(
    string Key,
    string Name,
    IReadOnlyList<CustomRuleCondition> Conditions,
    CustomRuleMatchMode MatchMode = CustomRuleMatchMode.All,
    FindingSeverity Severity = FindingSeverity.Warning,
    AuditCategory Category = AuditCategory.Custom,
    CustomRuleScope Scope = CustomRuleScope.Page,
    string? RecommendationKey = null,
    bool Enabled = true);

/// <summary>
/// One condition evaluation outcome inside a rule match.
/// </summary>
/// <param name="Field">Evaluated field.</param>
/// <param name="Operator">Applied operator.</param>
/// <param name="Actual">Observed value (null when absent).</param>
/// <param name="Matched">Whether the condition matched.</param>
public sealed record CustomRuleConditionResult(
    CustomRuleField Field,
    CustomRuleOperator Operator,
    string? Actual,
    bool Matched);

/// <summary>
/// A rule evaluation verdict for one page.
/// </summary>
/// <param name="RuleKey">Rule key (prefixed).</param>
/// <param name="RuleName">Display name.</param>
/// <param name="UrlId">Evaluated URL.</param>
/// <param name="Matched">Whether the rule fired.</param>
/// <param name="Conditions">Per-condition outcomes.</param>
public sealed record CustomRuleMatch(
    string RuleKey,
    string RuleName,
    long UrlId,
    bool Matched,
    IReadOnlyList<CustomRuleConditionResult> Conditions);

/// <summary>
/// Custom-rule options.
/// </summary>
/// <param name="TemplateKeys">Optional template key per URL id (template conditions).</param>
/// <param name="TemplateNames">Optional template name per URL id.</param>
/// <param name="SegmentMembers">Optional segment membership per URL id (segment conditions).</param>
/// <param name="SiteValues">
/// Optional site-aggregate values keyed by field name for site-scoped rules.
/// </param>
public sealed record CustomRuleOptions(
    IReadOnlyDictionary<long, string>? TemplateKeys = null,
    IReadOnlyDictionary<long, string>? TemplateNames = null,
    IReadOnlyDictionary<long, bool>? SegmentMembers = null,
    IReadOnlyDictionary<string, double>? SiteValues = null)
{
    /// <summary>Default options.</summary>
    public static CustomRuleOptions Default { get; } = new();
}

/// <summary>
/// JSON helpers for the custom-rule family. camelCase, deterministic, tolerant.
/// </summary>
public static class CustomRuleJson
{
    /// <summary>camelCase serializer options used for every custom-rule payload.</summary>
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
