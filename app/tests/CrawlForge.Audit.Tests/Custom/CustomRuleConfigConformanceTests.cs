using System.Text.Json;
using CrawlForge.Audit.Custom;
using CrawlForge.Audit.Tests.Custom.TestSupport;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Data.Migrations;
using CrawlForge.Data.Repositories;
using CrawlForge.Data.Sqlite;
using Xunit;

namespace CrawlForge.Audit.Tests.Custom;

/// <summary>
/// WP-12-07 custom rule DTO conformance (FS-CRAWL-001 §7.9/§7.16/§7.17;
/// criterion #24/#30/#31). The workpiece's named contract test
/// <c>CustomRuleConfigConformanceTests</c>.
/// </summary>
/// <remarks>
/// Real producer → real consumer: the typed configuration document the UI-04
/// tab produces is serialized, parsed by the REAL <see cref="CustomDefinitionPayload"/>
/// codec, mapped onto the LOCKED engine records, executed by the REAL
/// extractor/search/snippet engines over a stored page context, and persisted
/// through the REAL generic repositories into a real migrated SQLite database.
/// The REST boundary for this payload is the configuration wire member the
/// slice wiring workpiece (WP-12-18, Api/Controllers per D-053) adds; the
/// document shape asserted here is exactly the shape that member carries.
/// </remarks>
public sealed class CustomRuleConfigConformanceTests
{
    private const string FullPayloadJson = """
        {
          "rules": [
            { "name": "price", "selector": "rendered:.price @data-price", "valueType": 1, "allowMultiple": false, "maxLength": 32, "required": true },
            { "name": "tags", "selector": "both:li.tag", "valueType": 0, "allowMultiple": true, "maxLength": null, "required": false }
          ],
          "searchItems": [
            { "key": "deal", "pattern": "deal", "isRegex": false, "negativeTerms": ["sold out"], "rawMarkup": false, "pathInclude": ["/products"], "pathExclude": ["/drafts"] }
          ],
          "snippets": [
            { "key": "s1", "name": "Snippet", "javascript": "cf.submit('v', 1);", "maxRows": 25, "timeoutMs": 1500, "pathInclude": ["/pages"], "pathExclude": [] }
          ]
        }
        """;

    /// <summary>The document round-trips with typed values, bounds, source and scoping.</summary>
    [Fact]
    public void Payload_RoundTrips_TypedValuesBoundsSourceAndScoping()
    {
        CustomDefinitionPayload payload = CustomDefinitionPayload.Parse(FullPayloadJson);

        Assert.Equal(2, payload.Rules.Count);
        CustomExtractionRuleConfig price = payload.Rules[0];
        Assert.Equal("price", price.Name);
        Assert.Equal("rendered", price.Source.ToString().ToLowerInvariant());
        Assert.Equal(CustomExtractionTarget.Attribute, price.Target);
        Assert.Equal("data-price", price.AttributeName);
        Assert.Equal(ExtractedValueType.Number, price.ValueType);
        Assert.Equal(32, price.MaxLength);
        Assert.True(price.Required);

        CustomExtractionRuleConfig tags = payload.Rules[1];
        Assert.Equal(CustomExtractionSource.Both, tags.Source);
        Assert.True(tags.AllowMultiple);
        Assert.Null(tags.MaxLength);

        Assert.Single(payload.SearchItems);
        Assert.Equal(new[] { "sold out" }, payload.SearchItems[0].NegativeTerms);
        Assert.Equal(new[] { "/products" }, payload.SearchItems[0].PathScope!.IncludePrefixes);

        Assert.Single(payload.Snippets);
        Assert.Equal(1500, payload.Snippets[0].TimeoutMilliseconds);
        Assert.True(payload.Snippets[0].Isolated);

        // Serialize → parse is lossless.
        CustomDefinitionPayload reparsed = CustomDefinitionPayload.Parse(payload.Serialize());
        Assert.Equal(payload.Rules.Count, reparsed.Rules.Count);
        Assert.Equal(payload.SearchItems.Count, reparsed.SearchItems.Count);
        Assert.Equal(payload.Snippets.Count, reparsed.Snippets.Count);
        Assert.Equal(payload.Rules[0].Source, reparsed.Rules[0].Source);
        Assert.Equal(payload.Rules[0].Target, reparsed.Rules[0].Target);
        Assert.Equal(payload.Rules[0].AttributeName, reparsed.Rules[0].AttributeName);
    }

    /// <summary>The serialized document carries the camelCase wire keys the REST/config consumers read.</summary>
    [Fact]
    public void Serialize_UsesCamelCaseWireKeys_AndSelectorTokens()
    {
        CustomDefinitionPayload payload = CustomDefinitionPayload.Parse(FullPayloadJson);
        string json = payload.Serialize();

        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        Assert.Equal(JsonValueKind.Object, root.ValueKind);

        JsonElement rule = root.GetProperty("rules")[0];
        Assert.Equal("price", rule.GetProperty("name").GetString());
        Assert.Equal("rendered:.price @data-price", rule.GetProperty("selector").GetString());
        Assert.Equal(1, rule.GetProperty("valueType").GetInt32());
        Assert.True(rule.GetProperty("required").GetBoolean());
        Assert.False(rule.GetProperty("allowMultiple").GetBoolean());
        // Source token + capture-target suffix ride inside the locked selector string.
        Assert.Equal("rendered:.price @data-price", rule.GetProperty("selector").GetString());

        JsonElement item = root.GetProperty("searchItems")[0];
        Assert.Equal("deal", item.GetProperty("key").GetString());
        Assert.Equal("deal", item.GetProperty("pattern").GetString());
        Assert.Equal("sold out", item.GetProperty("negativeTerms")[0].GetString());
        Assert.False(item.GetProperty("rawMarkup").GetBoolean());

        JsonElement snippet = root.GetProperty("snippets")[0];
        Assert.Equal("cf.submit('v', 1);", snippet.GetProperty("javascript").GetString());
        Assert.Equal(1500, snippet.GetProperty("timeoutMs").GetInt32());
        Assert.Equal(25, snippet.GetProperty("maxRows").GetInt32());
    }

    /// <summary>
    /// A rules-only payload serializes to the BASELINE bare array — the shape
    /// the engine parser and the export dataset reader already accept — while a
    /// full payload uses the object document.
    /// </summary>
    [Fact]
    public void RulesOnly_SerializesToBaselineBareArray()
    {
        var payload = new CustomDefinitionPayload(
            [new CustomExtractionRuleConfig("price", ".price", ExtractedValueType.Number)],
            [],
            []);

        string json = payload.Serialize();
        using JsonDocument document = JsonDocument.Parse(json);
        Assert.Equal(JsonValueKind.Array, document.RootElement.ValueKind);
        Assert.Equal("price", document.RootElement[0].GetProperty("name").GetString());
        Assert.Equal(".price", document.RootElement[0].GetProperty("selector").GetString());

        // The engine parser accepts the baseline shape.
        CustomDefinitionPayload reparsed = CustomDefinitionPayload.Parse(json);
        Assert.Single(reparsed.Rules);
        Assert.Equal(CustomExtractionSource.Auto, reparsed.Rules[0].Source);
    }

    /// <summary>Malformed or empty payloads yield the empty definition set — never an exception.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-json")]
    [InlineData("{\"rules\":[{\"name\":\"\"}]}")]
    [InlineData("{\"rules\":[{\"name\":\"x\",\"valueType\":99}]}")]
    public void MalformedPayload_YieldsEmptyOrPartial_NeverThrows(string? json)
    {
        CustomDefinitionPayload payload = CustomDefinitionPayload.Parse(json);
        Assert.NotNull(payload);
        if (json == "{\"rules\":[{\"name\":\"x\",\"valueType\":99}]}")
        {
            // Unknown value type degrades to text; the rule still parses.
            Assert.Single(payload.Rules);
            Assert.Equal(ExtractedValueType.Text, payload.Rules[0].ValueType);
        }
    }

    /// <summary>
    /// The full document drives the real engines and persists through the real
    /// repositories: rendered/raw/both sources, path scoping, negative terms and
    /// snippet output all reach the stored rows.
    /// </summary>
    [Fact]
    public async Task Payload_DrivesRealEngines_AndPersistsThroughRealRepositories()
    {
        using var stack = await CustomConformanceStack.CreateAsync();
        DomDocument raw = CustomDomBuilder.Document(
            CustomContextFactory.PageUrl,
            CustomDomBuilder.Page("Raw", new[]
            {
                CustomDomBuilder.Div("price", CustomDomBuilder.Element("span", new Dictionary<string, string> { ["data-price"] = "19.99" })),
                CustomDomBuilder.Text("li", "alpha"),
                CustomDomBuilder.Text("li", "beta"),
            }));
        DomDocument rendered = CustomDomBuilder.Document(
            CustomContextFactory.PageUrl,
            CustomDomBuilder.Page("Rendered", new[]
            {
                CustomDomBuilder.Div("price", CustomDomBuilder.Element("span", new Dictionary<string, string> { ["data-price"] = "21.50" })),
                CustomDomBuilder.Text("li", "gamma"),
            }));

        const string payloadJson = """
            {
              "rules": [
                { "name": "rawPrice", "selector": "raw:.price span @data-price", "valueType": 1 },
                { "name": "renderedPrice", "selector": "rendered:.price span @data-price", "valueType": 1 },
                { "name": "bothPrice", "selector": "both:.price span @data-price", "valueType": 1, "allowMultiple": true },
                { "name": "tags", "selector": "li", "valueType": 0, "allowMultiple": true }
              ],
              "searchItems": [
                { "key": "gamma", "pattern": "gamma", "isRegex": false, "negativeTerms": ["sold out"], "rawMarkup": false }
              ],
              "snippets": [
                { "key": "s1", "name": "Snippet", "javascript": "cf.submit('v', 7);", "maxRows": 10, "timeoutMs": 1000 }
              ]
            }
            """;

        PageAuditContext context = CustomContextFactory.Context(
            document: raw,
            renderedDocument: rendered,
            renderingMode: RenderMode.Always);

        var pipeline = new CustomContentPipeline();
        CustomContentOutcome outcome = await pipeline.RunAsync(context, payloadJson);

        Assert.Equal(5, outcome.Values.Count);          // raw 1 + rendered 1 + both 2 + tags 1
        Assert.Contains(outcome.Values, v => v.RuleName == "rawPrice" && v.ValueJson == "19.99");
        Assert.Contains(outcome.Values, v => v.RuleName == "renderedPrice" && v.ValueJson == "21.50");
        Assert.Equal(2, outcome.Values.Count(v => v.RuleName == "bothPrice"));
        Assert.Contains(outcome.Values, v => v.RuleName == "tags" && v.Ordinal == 0);

        ContentSearchMatch search = Assert.Single(outcome.Matches);
        Assert.Equal("gamma", search.ItemKey);
        Assert.Equal(1, search.MatchCount);

        SnippetResultDraft snippet = Assert.Single(outcome.Snippets);
        Assert.Equal("s1", snippet.SnippetKey);
        using (JsonDocument rows = JsonDocument.Parse(snippet.RowsJson))
        {
            Assert.Equal(7, rows.RootElement[0].GetProperty("v").GetInt32());
        }

        // Persist through the real repositories and read back.
        foreach (ExtractedValueDraft value in outcome.Values)
        {
            await stack.Extracted.CreateAsync(new ExtractedContentDto(
                0, CustomContextFactory.AuditId, CustomContextFactory.UrlId, value.RuleName, value.Ordinal,
                value.ValueJson, value.ValueType, value.IsInvalid, value.IsTruncated));
        }
        foreach (ContentSearchMatch match in outcome.Matches)
        {
            await stack.SearchResults.CreateAsync(new ContentSearchResultDto(
                0, CustomContextFactory.AuditId, CustomContextFactory.UrlId, match.ItemKey, match.MatchCount,
                JsonSerializer.Serialize(match.Snippets)));
        }
        foreach (SnippetResultDraft draft in outcome.Snippets)
        {
            await stack.Snippets.CreateAsync(new SnippetResultDto(
                0, CustomContextFactory.AuditId, CustomContextFactory.UrlId, draft.SnippetKey, draft.ColumnsJson, draft.RowsJson));
        }

        PagedResult<ExtractedContentDto> stored = await stack.Extracted.ListAsync(new ListQuery(
            Filters: new Dictionary<string, string> { ["AuditId"] = CustomContextFactory.AuditId.ToString(System.Globalization.CultureInfo.InvariantCulture) }));
        Assert.Equal(5, stored.Items.Count);
        Assert.Contains(stored.Items, row => row.RuleName == "rawPrice" && row.TypedValueJson == "19.99");
        Assert.Contains(stored.Items, row => row.RuleName == "renderedPrice" && row.TypedValueJson == "21.50");
    }

    /// <summary>Negative terms suppress a match on the same page (real search options).</summary>
    [Fact]
    public async Task NegativeTerms_SuppressMatch_OnTheRealSearchOptions()
    {
        DomDocument document = CustomDomBuilder.Document(
            CustomContextFactory.PageUrl,
            CustomDomBuilder.Page("Deal", new[] { CustomDomBuilder.Text("p", "deal — sold out") }));

        const string payloadJson = """
            { "searchItems": [ { "key": "deal", "pattern": "deal", "negativeTerms": ["sold out"] } ] }
            """;

        PageAuditContext context = CustomContextFactory.Context(document: document);
        CustomContentOutcome outcome = await new CustomContentPipeline().RunAsync(context, payloadJson);

        Assert.Equal(0, Assert.Single(outcome.Matches).MatchCount);
    }

    private sealed class CustomConformanceStack : IDisposable
    {
        private readonly TempDirectory _temp;

        private CustomConformanceStack(TempDirectory temp, SqliteDbProvider provider)
        {
            _temp = temp;
            Provider = provider;
            Extracted = new SqlRepository<ExtractedContentDto>(provider);
            SearchResults = new SqlRepository<ContentSearchResultDto>(provider);
            Snippets = new SqlRepository<SnippetResultDto>(provider);
            Urls = new SqlRepository<UrlRecordDto>(provider);
        }

        public SqliteDbProvider Provider { get; }

        public SqlRepository<ExtractedContentDto> Extracted { get; }

        public SqlRepository<ContentSearchResultDto> SearchResults { get; }

        public SqlRepository<SnippetResultDto> Snippets { get; }

        public SqlRepository<UrlRecordDto> Urls { get; }

        public static async Task<CustomConformanceStack> CreateAsync()
        {
            var temp = new TempDirectory();
            var provider = new SqliteDbProvider(new SqliteProviderOptions
            {
                DatabasePath = Path.Combine(temp.RootPath, "test.db"),
            });
            var migrator = new SchemaMigrator(provider);
            await migrator.MigrateAsync();

            var stack = new CustomConformanceStack(temp, provider);
            await stack.SeedAsync();
            return stack;
        }

        private async Task SeedAsync()
        {
            var projects = new SqlRepository<ProjectDto>(Provider);
            ProjectDto project = await projects.CreateAsync(new ProjectDto(
                0, "test-project", null, null, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, null, false));

            var configurations = new SqlRepository<CrawlConfigurationDto>(Provider);
            CrawlConfigurationDto configuration = await configurations.CreateAsync(
                CustomContextFactory.Configuration() with { Id = 0, ProjectId = project.Id });

            var audits = new SqlRepository<AuditDto>(Provider);
            await audits.CreateAsync(new AuditDto(
                0, project.Id, configuration.Id, "{}", AuditStatus.Completed, AuditPhase.Finished,
                DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, "{}", "test-engine", false));

            await Urls.CreateAsync(CustomContextFactory.UrlRecord() with { Id = 0 });
        }

        public void Dispose()
        {
            Provider.Dispose();
            _temp.Dispose();
        }
    }
}
