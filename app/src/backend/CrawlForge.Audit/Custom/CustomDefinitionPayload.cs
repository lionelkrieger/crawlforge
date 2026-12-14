using System.Text.Json;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.Custom;

/// <summary>
/// Per-rule extraction source selection (FS-CRAWL-001 §7.9, CAP-G-157:
/// "Extraction source selectable: raw HTML, rendered DOM, or both").
/// </summary>
/// <remarks>
/// <para><see cref="Auto"/> is the baseline: rendering mode with a stored
/// rendered document uses the rendered DOM, otherwise the raw response DOM.
/// The source travels in the locked <see cref="CustomExtractionRule.Selector"/>
/// string as a leading <c>raw:</c> / <c>rendered:</c> / <c>both:</c> token —
/// the selector is an opaque string to the locked DTO, so no contract member
/// is required. <see cref="CustomDefinitionPayload"/> mirrors it as a typed
/// field for configuration UIs.</para>
/// </remarks>
public enum CustomExtractionSource
{
    /// <summary>Baseline: rendered when the audit rendered, otherwise raw.</summary>
    Auto = 0,

    /// <summary>Always the raw response document.</summary>
    Raw = 1,

    /// <summary>Always the post-render document.</summary>
    Rendered = 2,

    /// <summary>Both documents, raw values first then rendered values.</summary>
    Both = 3
}

/// <summary>
/// Capture target of an extraction rule (FS-CRAWL-001 §7.9, CAP-G-156:
/// "inner text, inner HTML, whole element, specific attribute").
/// </summary>
public enum CustomExtractionTarget
{
    /// <summary>Element text (baseline).</summary>
    Text = 0,

    /// <summary>Inner markup.</summary>
    InnerMarkup = 1,

    /// <summary>Whole element (outer markup).</summary>
    OuterMarkup = 2,

    /// <summary>A named attribute.</summary>
    Attribute = 3
}

/// <summary>
/// One typed extraction-rule configuration (FS-CRAWL-001 §7.9). The
/// configuration document is richer than the locked
/// <see cref="CustomExtractionRule"/> engine record: source, capture target and
/// path scope ride beside it. <see cref="CustomDefinitionPayload"/> maps the
/// two directions without editing the locked contract.
/// </summary>
/// <param name="Name">Rule name (dynamic column label).</param>
/// <param name="Selector">Selector body WITHOUT the source token (method prefixes and capture suffixes preserved).</param>
/// <param name="ValueType">Typed value kind.</param>
/// <param name="AllowMultiple">Whether multiple values per page are captured.</param>
/// <param name="MaxLength">Optional per-value length cap.</param>
/// <param name="Required">Whether a missing value is flagged invalid.</param>
/// <param name="Source">Document source selection.</param>
/// <param name="Target">Capture target.</param>
/// <param name="AttributeName">Attribute name when <paramref name="Target"/> is <see cref="CustomExtractionTarget.Attribute"/>.</param>
/// <param name="PathScope">Optional URL-path scoping.</param>
public sealed record CustomExtractionRuleConfig(
    string Name,
    string Selector,
    ExtractedValueType ValueType,
    bool AllowMultiple = false,
    int? MaxLength = null,
    bool Required = false,
    CustomExtractionSource Source = CustomExtractionSource.Auto,
    CustomExtractionTarget Target = CustomExtractionTarget.Text,
    string? AttributeName = null,
    PathScope? PathScope = null);

/// <summary>
/// One typed custom-search configuration (FS-CRAWL-001 §7.16, CAP-G-160/161).
/// Negative terms, targeting and path scoping ride beside the locked
/// <see cref="CustomSearchItem"/> record and map onto
/// <see cref="CustomSearchOptions"/>.
/// </summary>
/// <param name="Key">Stable item key.</param>
/// <param name="Pattern">Search pattern.</param>
/// <param name="IsRegex">Whether the pattern is a regular expression.</param>
/// <param name="NegativeTerms">Terms that must be absent for a match.</param>
/// <param name="RawMarkup">true searches raw markup; false searches scoped visible text.</param>
/// <param name="PathScope">Optional URL-path scoping.</param>
public sealed record CustomSearchItemConfig(
    string Key,
    string Pattern,
    bool IsRegex = false,
    IReadOnlyList<string>? NegativeTerms = null,
    bool RawMarkup = false,
    PathScope? PathScope = null);

/// <summary>
/// One typed JavaScript-snippet configuration (FS-CRAWL-001 §7.17). Timeout and
/// path scoping ride beside the locked <see cref="JsSnippetDefinition"/> record
/// and map onto <see cref="JsSnippetOptions"/>.
/// </summary>
/// <param name="Key">Stable snippet key.</param>
/// <param name="Name">Display name.</param>
/// <param name="JavaScript">Snippet source (local user artifact, exclusion E1).</param>
/// <param name="MaxRows">Row bound for the snippet output.</param>
/// <param name="TimeoutMilliseconds">Optional per-snippet execution timeout override.</param>
/// <param name="PathScope">Optional URL-path scoping.</param>
/// <param name="Isolated">Whether the isolated wrapper is required (always true; the runner has no unisolated mode).</param>
public sealed record JsSnippetConfig(
    string Key,
    string Name,
    string JavaScript,
    int MaxRows = 100,
    int? TimeoutMilliseconds = null,
    PathScope? PathScope = null,
    bool Isolated = true);

/// <summary>
/// The configuration-side definition payload for the custom content family
/// (FS-CRAWL-001 §7.9/§7.16/§7.17). It is the typed form of the JSON document
/// stored in <c>crawl_configurations.custom_extraction_rules_json</c> and parsed
/// by the audit engine; the locked records (<see cref="CustomExtractionRule"/>,
/// <see cref="CustomSearchItem"/>, <see cref="JsSnippetDefinition"/>) remain the
/// engine-facing shapes.
/// </summary>
/// <remarks>
/// <para><b>Wire shape</b> (camelCase, tolerant on read):
/// <code>
/// { "rules":      [ { "name", "selector", "valueType", "allowMultiple", "maxLength", "required" } ],
///   "searchItems":[ { "key", "pattern", "isRegex", "negativeTerms", "rawMarkup", "pathInclude", "pathExclude" } ],
///   "snippets":   [ { "key", "name", "javascript", "maxRows", "timeoutMs", "pathInclude", "pathExclude" } ] }
/// </code>
/// A bare JSON array is accepted as rules-only, matching the engine's parser.
/// </para>
/// <para><b>Source encoding.</b> A non-auto extraction source is written as a
/// leading token in the rule's <c>selector</c> (<c>raw:</c>, <c>rendered:</c>,
/// <c>both:</c>) so the locked engine parser preserves it and the extractor can
/// honour it without a contract member. <see cref="EncodeSelector"/> /
/// <see cref="DecodeSelector"/> are the single codecs.</para>
/// </remarks>
public sealed record CustomDefinitionPayload(
    IReadOnlyList<CustomExtractionRuleConfig> Rules,
    IReadOnlyList<CustomSearchItemConfig> SearchItems,
    IReadOnlyList<JsSnippetConfig> Snippets)
{
    /// <summary>An empty payload (no custom definitions).</summary>
    public static CustomDefinitionPayload Empty { get; } = new([], [], []);

    /// <summary>True when the payload carries no definitions at all.</summary>
    public bool IsEmpty => Rules.Count == 0 && SearchItems.Count == 0 && Snippets.Count == 0;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Tolerantly parses the configuration payload. Malformed JSON, a malformed
    /// member, or an unknown value type yields the definitions that did parse
    /// (never throws) — a bad user payload must never fail an audit.
    /// </summary>
    /// <param name="json">Raw configuration payload; null/blank = empty.</param>
    /// <returns>The parsed payload; never null.</returns>
    public static CustomDefinitionPayload Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Empty;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind switch
            {
                JsonValueKind.Array => new CustomDefinitionPayload(ParseRules(document.RootElement), [], []),
                JsonValueKind.Object => new CustomDefinitionPayload(
                    ParseRules(Get(document.RootElement, "rules")),
                    ParseSearchItems(Get(document.RootElement, "searchItems")),
                    ParseSnippets(Get(document.RootElement, "snippets"))),
                _ => Empty
            };
        }
        catch (JsonException)
        {
            return Empty;
        }
    }

    /// <summary>
    /// Serializes the payload to the camelCase wire document. A rules-only
    /// payload emits the BASELINE bare array (the shape the engine parser, the
    /// export dataset reader and every pre-existing consumer already accept);
    /// a payload carrying search items or snippets emits the object document
    /// with <c>rules</c>/<c>searchItems</c>/<c>snippets</c>. Both shapes parse
    /// back to the same definitions.
    /// </summary>
    /// <returns>The JSON text.</returns>
    public string Serialize()
    {
        RuleWire[] rules = Rules.Select(rule => new RuleWire(
            rule.Name,
            CustomSelectorEncoding.Encode(rule),
            (int)rule.ValueType,
            rule.AllowMultiple,
            rule.MaxLength,
            rule.Required)).ToArray();

        if (SearchItems.Count == 0 && Snippets.Count == 0)
        {
            return JsonSerializer.Serialize(rules, JsonOptions);
        }

        var wire = new PayloadWire(
            rules,
            SearchItems.Select(item => new SearchItemWire(
                item.Key,
                item.Pattern,
                item.IsRegex,
                item.NegativeTerms,
                item.RawMarkup,
                item.PathScope?.IncludePrefixes,
                item.PathScope?.ExcludePrefixes)).ToArray(),
            Snippets.Select(snippet => new SnippetWire(
                snippet.Key,
                snippet.Name,
                snippet.JavaScript,
                snippet.MaxRows,
                snippet.TimeoutMilliseconds,
                snippet.PathScope?.IncludePrefixes,
                snippet.PathScope?.ExcludePrefixes)).ToArray());

        return JsonSerializer.Serialize(wire, JsonOptions);
    }

    /// <summary>Maps the rules onto the locked engine record shape.</summary>
    public IReadOnlyList<CustomExtractionRule> ToLockedRules() =>
        Rules.Select(rule => new CustomExtractionRule(
            rule.Name,
            CustomSelectorEncoding.Encode(rule),
            rule.ValueType,
            rule.AllowMultiple,
            rule.MaxLength,
            rule.Required)).ToArray();

    /// <summary>Maps the search items onto the locked engine record shape.</summary>
    public IReadOnlyList<CustomSearchItem> ToLockedSearchItems() =>
        SearchItems.Select(item => new CustomSearchItem(item.Key, item.Pattern, item.IsRegex)).ToArray();

    /// <summary>Maps the snippets onto the locked engine record shape.</summary>
    public IReadOnlyList<JsSnippetDefinition> ToLockedSnippets() =>
        Snippets.Select(snippet => new JsSnippetDefinition(
            snippet.Key, snippet.Name, snippet.JavaScript, snippet.MaxRows)).ToArray();

    /// <summary>
    /// Builds the extractor options for this payload: per-rule source and path
    /// scoping. The audit engine constructs a per-audit extractor from this
    /// (the DI singleton keeps the documented defaults).
    /// </summary>
    public CustomExtractionOptions ToExtractionOptions() => new()
    {
        PathScopes = Rules.Where(r => r.PathScope is not null)
            .ToDictionary(r => r.Name, r => r.PathScope!, StringComparer.Ordinal),
        RuleSources = Rules.Where(r => r.Source != CustomExtractionSource.Auto)
            .ToDictionary(r => r.Name, r => r.Source, StringComparer.Ordinal)
    };

    /// <summary>
    /// Merges this payload's per-rule source/path scoping onto the composition
    /// root's extractor defaults, preserving every documented bound.
    /// </summary>
    /// <param name="defaults">The DI-registered extractor options.</param>
    /// <returns>The per-audit options.</returns>
    public CustomExtractionOptions MergeExtractionOptions(CustomExtractionOptions defaults) => defaults with
    {
        PathScopes = Rules.Where(r => r.PathScope is not null)
            .ToDictionary(r => r.Name, r => r.PathScope!, StringComparer.Ordinal),
        RuleSources = Rules.Where(r => r.Source != CustomExtractionSource.Auto)
            .ToDictionary(r => r.Name, r => r.Source, StringComparer.Ordinal)
    };

    /// <summary>
    /// Merges this payload's negative terms/targeting/scoping onto the
    /// composition root's search defaults.
    /// </summary>
    /// <param name="defaults">The DI-registered search options.</param>
    /// <returns>The per-audit options.</returns>
    public CustomSearchOptions MergeSearchOptions(CustomSearchOptions defaults) => defaults with
    {
        NegativeTerms = SearchItems.Where(i => i.NegativeTerms is { Count: > 0 })
            .ToDictionary(i => i.Key, i => i.NegativeTerms!, StringComparer.Ordinal),
        RawMarkupTargets = SearchItems.Where(i => i.RawMarkup)
            .ToDictionary(i => i.Key, i => i.RawMarkup, StringComparer.Ordinal),
        PathScopes = SearchItems.Where(i => i.PathScope is not null)
            .ToDictionary(i => i.Key, i => i.PathScope!, StringComparer.Ordinal)
    };

    /// <summary>
    /// Merges this payload's per-snippet timeouts/scoping onto the composition
    /// root's snippet defaults.
    /// </summary>
    /// <param name="defaults">The DI-registered snippet options.</param>
    /// <returns>The per-audit options.</returns>
    public JsSnippetOptions MergeSnippetOptions(JsSnippetOptions defaults) => defaults with
    {
        TimeoutOverrides = Snippets.Where(s => s.TimeoutMilliseconds is > 0)
            .ToDictionary(s => s.Key, s => TimeSpan.FromMilliseconds(s.TimeoutMilliseconds!.Value), StringComparer.Ordinal),
        PathScopes = Snippets.Where(s => s.PathScope is not null)
            .ToDictionary(s => s.Key, s => s.PathScope!, StringComparer.Ordinal)
    };

    /// <summary>
    /// Builds the search options for this payload: negative terms, targeting
    /// and path scoping keyed by item key.
    /// </summary>
    public CustomSearchOptions ToSearchOptions() => new()
    {
        NegativeTerms = SearchItems.Where(i => i.NegativeTerms is { Count: > 0 })
            .ToDictionary(i => i.Key, i => i.NegativeTerms!, StringComparer.Ordinal),
        RawMarkupTargets = SearchItems.Where(i => i.RawMarkup)
            .ToDictionary(i => i.Key, i => i.RawMarkup, StringComparer.Ordinal),
        PathScopes = SearchItems.Where(i => i.PathScope is not null)
            .ToDictionary(i => i.Key, i => i.PathScope!, StringComparer.Ordinal)
    };

    /// <summary>
    /// Builds the snippet options for this payload: per-snippet timeout and path
    /// scoping.
    /// </summary>
    public JsSnippetOptions ToSnippetOptions() => new()
    {
        TimeoutOverrides = Snippets.Where(s => s.TimeoutMilliseconds is > 0)
            .ToDictionary(s => s.Key, s => TimeSpan.FromMilliseconds(s.TimeoutMilliseconds!.Value), StringComparer.Ordinal),
        PathScopes = Snippets.Where(s => s.PathScope is not null)
            .ToDictionary(s => s.Key, s => s.PathScope!, StringComparer.Ordinal)
    };

    private static JsonElement Get(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Array ? value : default;

    private static bool IsArray(JsonElement element) => element.ValueKind == JsonValueKind.Array;

    private static IReadOnlyList<CustomExtractionRuleConfig> ParseRules(JsonElement element)
    {
        var rules = new List<CustomExtractionRuleConfig>();
        if (!IsArray(element))
        {
            return rules;
        }

        foreach (JsonElement item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            string name = GetString(item, "name");
            if (name.Length == 0)
            {
                continue;
            }

            string rawSelector = GetString(item, "selector");
            var (source, target, attributeName, body) = CustomSelectorEncoding.Decode(rawSelector);
            rules.Add(new CustomExtractionRuleConfig(
                name,
                body,
                GetValueType(item),
                GetBoolean(item, "allowMultiple"),
                GetInt32(item, "maxLength"),
                GetBoolean(item, "required"),
                source,
                target,
                attributeName,
                ParsePathScope(item)));
        }

        return rules;
    }

    private static IReadOnlyList<CustomSearchItemConfig> ParseSearchItems(JsonElement element)
    {
        var items = new List<CustomSearchItemConfig>();
        if (!IsArray(element))
        {
            return items;
        }

        foreach (JsonElement item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            string key = GetString(item, "key");
            if (key.Length == 0)
            {
                continue;
            }

            items.Add(new CustomSearchItemConfig(
                key,
                GetString(item, "pattern"),
                GetBoolean(item, "isRegex"),
                GetStringList(item, "negativeTerms"),
                GetBoolean(item, "rawMarkup"),
                ParsePathScope(item)));
        }

        return items;
    }

    private static IReadOnlyList<JsSnippetConfig> ParseSnippets(JsonElement element)
    {
        var snippets = new List<JsSnippetConfig>();
        if (!IsArray(element))
        {
            return snippets;
        }

        foreach (JsonElement item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            string key = GetString(item, "key");
            if (key.Length == 0)
            {
                continue;
            }

            snippets.Add(new JsSnippetConfig(
                key,
                GetString(item, "name"),
                GetString(item, "javascript"),
                GetInt32(item, "maxRows") ?? 100,
                GetInt32(item, "timeoutMs"),
                ParsePathScope(item),
                item.TryGetProperty("isolated", out JsonElement isolated) && isolated.ValueKind == JsonValueKind.False ? false : true));
        }

        return snippets;
    }

    private static PathScope? ParsePathScope(JsonElement item)
    {
        IReadOnlyList<string> include = GetStringList(item, "pathInclude");
        IReadOnlyList<string> exclude = GetStringList(item, "pathExclude");
        return include.Count == 0 && exclude.Count == 0 ? null : new PathScope(include, exclude);
    }

    private static ExtractedValueType GetValueType(JsonElement item)
    {
        if (!item.TryGetProperty("valueType", out JsonElement value))
        {
            return ExtractedValueType.Text;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number => value.TryGetInt32(out int number) && number is >= 0 and <= 3
                ? (ExtractedValueType)number
                : ExtractedValueType.Text,
            JsonValueKind.String => value.GetString()?.ToLowerInvariant() switch
            {
                "number" => ExtractedValueType.Number,
                "boolean" => ExtractedValueType.Boolean,
                "datetime" => ExtractedValueType.DateTime,
                _ => ExtractedValueType.Text
            },
            _ => ExtractedValueType.Text
        };
    }

    private static string GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private static bool GetBoolean(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.True;

    private static int? GetInt32(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.Number)
        {
            return null;
        }

        return value.TryGetInt32(out int number) ? number : null;
    }

    private static IReadOnlyList<string> GetStringList(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return value.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString()!)
            .Where(item => item.Length > 0)
            .ToArray();
    }
}

/// <summary>Wire shape of one extraction rule (camelCase; valueType is the locked numeric enum).</summary>
internal sealed record RuleWire(
    string name,
    string selector,
    int valueType,
    bool allowMultiple,
    int? maxLength,
    bool required);

/// <summary>Wire shape of one custom-search item.</summary>
internal sealed record SearchItemWire(
    string key,
    string pattern,
    bool isRegex,
    IReadOnlyList<string>? negativeTerms,
    bool rawMarkup,
    IReadOnlyList<string>? pathInclude,
    IReadOnlyList<string>? pathExclude);

/// <summary>Wire shape of one JavaScript snippet.</summary>
internal sealed record SnippetWire(
    string key,
    string name,
    string javascript,
    int maxRows,
    int? timeoutMs,
    IReadOnlyList<string>? pathInclude,
    IReadOnlyList<string>? pathExclude);

/// <summary>Wire shape of the whole configuration payload.</summary>
internal sealed record PayloadWire(
    IReadOnlyList<RuleWire> rules,
    IReadOnlyList<SearchItemWire> searchItems,
    IReadOnlyList<SnippetWire> snippets);
