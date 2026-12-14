using System.Text.Json;
using System.Text.RegularExpressions;
using CrawlForge.Audit.Segmentation;
using CrawlForge.ContractConformance.Tests.Harness;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Data.Repositories;
using CrawlForge.Data.Sqlite;
using Xunit;

namespace CrawlForge.ContractConformance.Tests;

/// <summary>
/// WP-12-A4 (D-060) saved-segment wire conformance. The producer is the REAL
/// REST segments route over the REAL saved_views table (surface key "segments")
/// and the REAL <see cref="SavedViewSegmentStore"/>; the consumers are the
/// frontend contract mirror (<c>contracts/api/segments.ts</c>, asserted here and
/// by FrontendMirrorParityTests) and the runtime guard the segment picker uses.
/// A persisted segment containing <c>/pages/*.html</c> is evaluated over a real
/// audit's stored URL records through <see cref="SegmentEvaluator.Aggregate"/>
/// and its member count is asserted. No migration, no direct SegmentStore
/// exposure.
/// </summary>
[Collection(LiveBackendCollection.Name)]
public sealed class SegmentWireConformanceTests
{
    private readonly LiveBackendFixture _fixture;

    /// <summary>Creates the suite over the shared live backend.</summary>
    /// <param name="fixture">Shared live-backend fixture.</param>
    public SegmentWireConformanceTests(LiveBackendFixture fixture) => _fixture = fixture;

    /// <summary>
    /// Producer → real route → real frontend contract mirror: a persisted
    /// segment's exact JSON member set matches the frozen segments.ts DTO, and
    /// the row lands in saved_views under the "segments" surface key with the
    /// rule tree in filter_json.
    /// </summary>
    [Fact]
    public async Task PersistedSegment_ReachesTheRealRouteWire()
    {
        var created = await Rest.PostDataAsync(_fixture.Http, "/api/segments", new
        {
            name = "Mirror pages",
            ruleTree = new
            {
                include = new[] { new { kind = "pathpattern", value = "/pages/*.html", negate = false, caseSensitive = false } },
                exclude = Array.Empty<object>()
            }
        });

        var id = created.GetProperty("id").GetString()!;
        try
        {
            // The exact wire member set the frontend mirror declares.
            var members = created.EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            Assert.Equal(
                ["count", "createdAt", "id", "name", "ruleTree", "savedQueryId", "sourceKind", "updatedAt"],
                members);
            Assert.Equal("Mirror pages", created.GetProperty("name").GetString());
            Assert.Equal("rules", created.GetProperty("sourceKind").GetString());
            Assert.True(!created.TryGetProperty("savedQueryId", out var savedQuery) || savedQuery.ValueKind == JsonValueKind.Null);
            Assert.Equal(0, created.GetProperty("count").GetInt32());
            Assert.Equal("pathpattern", created.GetProperty("ruleTree").GetProperty("include")[0].GetProperty("kind").GetString());
            Assert.Equal("/pages/*.html", created.GetProperty("ruleTree").GetProperty("include")[0].GetProperty("value").GetString());

            // The real frontend consumer contract declares every produced member.
            string mirror = File.ReadAllText(RepoPaths.FrontendSegmentsTs);
            foreach (string field in new[]
            {
                "readonly id: EntityId;",
                "readonly name: string;",
                "readonly sourceKind: SegmentSourceKindWire;",
                "readonly ruleTree: SegmentRuleTree;",
                "readonly savedQueryId?: string | null;",
                "readonly count: number;",
                "readonly createdAt: IsoTimestamp;",
                "readonly updatedAt: IsoTimestamp;",
            })
            {
                Assert.Contains(field, mirror, StringComparison.Ordinal);
            }

            Assert.Contains("export function isSegment(value: unknown): value is Segment", mirror, StringComparison.Ordinal);
        }
        finally
        {
            await Rest.SendAsync(_fixture.Http, "DELETE", $"/api/segments?id={id}");
        }
    }

    /// <summary>
    /// The done_when proof: a persisted segment whose rule tree contains
    /// <c>/pages/*.html</c> evaluates over the audit's stored URL records to the
    /// correct member count (include OR, exclude wins), through the real route.
    /// </summary>
    [Fact]
    public async Task PersistedPagesRule_EvaluatesToMemberCount()
    {
        using var provider = new SqliteDbProvider(new SqliteProviderOptions { DatabasePath = _fixture.DbPath });
        var audits = new SqlRepository<AuditDto>(provider);
        var urls = new SqlRepository<UrlRecordDto>(provider);
        var savedViews = new SqlRepository<SavedViewDto>(provider);
        var auditId = await CreateSyntheticAuditAsync(audits);
        var createdUrls = new List<UrlRecordDto>();
        string? segmentId = null;
        try
        {
            createdUrls.Add(await CreateSyntheticUrlAsync(urls, auditId, "/pages/one.html"));
            createdUrls.Add(await CreateSyntheticUrlAsync(urls, auditId, "/pages/two.html"));
            createdUrls.Add(await CreateSyntheticUrlAsync(urls, auditId, "/pages/three"));
            createdUrls.Add(await CreateSyntheticUrlAsync(urls, auditId, "/about.html"));

            var created = await Rest.PostDataAsync(_fixture.Http, "/api/segments", new
            {
                name = "HTML pages",
                ruleTree = new
                {
                    include = new[] { new { kind = "pathpattern", value = "/pages/*.html", negate = false, caseSensitive = false } },
                    exclude = Array.Empty<object>()
                }
            });
            segmentId = created.GetProperty("id").GetString()!;

            // The persisted row is a saved_views row under the segments surface,
            // with the rule tree riding filter_json (no schema change).
            var row = await savedViews.GetByIdAsync(long.Parse(segmentId, System.Globalization.CultureInfo.InvariantCulture));
            Assert.NotNull(row);
            Assert.Equal("segments", row!.TargetSurface);
            Assert.Contains("/pages/*.html", row.FilterJson, StringComparison.Ordinal);
            Assert.Contains("\"kind\":\"pathpattern\"", row.FilterJson, StringComparison.Ordinal);

            // Surface isolation: the segment is NOT a saved query.
            var queries = await Rest.GetDataAsync(_fixture.Http, "/api/queries?search=HTML");
            Assert.Equal(0, queries.GetArrayLength());

            // Audit-scoped member count: 2 of the 4 URLs are /pages/*.html.
            var list = await Rest.GetDataAsync(_fixture.Http, $"/api/segments?auditId={auditId}");
            var segment = list.EnumerateArray().Single(s => s.GetProperty("id").GetString() == segmentId);
            Assert.Equal(2, segment.GetProperty("count").GetInt32());
            Assert.Equal("HTML pages", segment.GetProperty("name").GetString());

            // The engine binding agrees with the route: the persisted definition
            // evaluates to the same member count through SegmentEvaluator.Aggregate.
            var persisted = SavedViewSegmentStore.ToPersisted(row);
            var candidates = createdUrls.Select(url => SegmentCandidateFactory.FromUrlRecord(url)).ToList();
            var matches = new SegmentEvaluator().Evaluate(persisted.Definition, candidates);
            var aggregate = SegmentEvaluator.Aggregate(persisted.Definition, matches);
            Assert.Equal(2, aggregate.MatchedUrlCount);

            await _fixture.SaveCaptureAsync("wp12-a4-segment-wire.json", segment.Clone());
        }
        finally
        {
            if (segmentId is not null)
            {
                await Rest.SendAsync(_fixture.Http, "DELETE", $"/api/segments?id={segmentId}");
            }

            foreach (var url in createdUrls)
            {
                await urls.DeleteAsync(url.Id);
            }

            await audits.DeleteAsync(auditId);
        }
    }

    /// <summary>
    /// CRUD round-trips through the real routes: create, rename + replace the
    /// rule tree, authored-from-saved-query provenance, delete and the sibling
    /// not-found envelope.
    /// </summary>
    [Fact]
    public async Task SegmentCrud_RoundTripsThroughRealRoutes()
    {
        var query = await Rest.PostDataAsync(_fixture.Http, "/api/queries", new
        {
            name = "Segment source query",
            ruleTree = new
            {
                kind = "group",
                @operator = "and",
                children = new[] { new { kind = "condition", field = "path", @operator = "startsWith", value = "/pages" } }
            }
        });
        var queryId = query.GetProperty("id").GetString()!;
        string? segmentId = null;
        try
        {
            var created = await Rest.PostDataAsync(_fixture.Http, "/api/segments", new
            {
                name = "Pages",
                ruleTree = new
                {
                    include = new[] { new { kind = "pathpattern", value = "/pages/*", negate = false, caseSensitive = false } },
                    exclude = Array.Empty<object>()
                },
                savedQueryId = queryId
            });
            segmentId = created.GetProperty("id").GetString()!;
            Assert.Equal("savedquery", created.GetProperty("sourceKind").GetString());
            Assert.Equal(queryId, created.GetProperty("savedQueryId").GetString());
            var createdAt = created.GetProperty("createdAt").GetString()!;
            Assert.False(string.IsNullOrWhiteSpace(createdAt));

            var renamed = await Rest.SendAsync(_fixture.Http, "PUT", "/api/segments", new
            {
                id = segmentId,
                name = "All pages",
                ruleTree = new
                {
                    include = new[] { new { kind = "pathpattern", value = "/pages/*", negate = false, caseSensitive = false } },
                    exclude = new[] { new { kind = "indexable", value = "false", negate = false, caseSensitive = false } }
                }
            });
            Assert.Equal(200, renamed.Status);
            var renamedData = renamed.Root.GetProperty("data");
            Assert.Equal("All pages", renamedData.GetProperty("name").GetString());
            Assert.Equal(1, renamedData.GetProperty("ruleTree").GetProperty("exclude").GetArrayLength());
            Assert.Equal(createdAt, renamedData.GetProperty("createdAt").GetString());
            Assert.False(string.IsNullOrWhiteSpace(renamedData.GetProperty("updatedAt").GetString()));

            var list = await Rest.GetDataAsync(_fixture.Http, "/api/segments?search=pages");
            Assert.Contains(
                list.EnumerateArray().ToArray(),
                s => s.GetProperty("id").GetString() == segmentId);

            var deleted = await Rest.SendAsync(_fixture.Http, "DELETE", $"/api/segments?id={segmentId}");
            Assert.Equal(200, deleted.Status);
            Assert.True(deleted.Root.GetProperty("data").GetProperty("deleted").GetBoolean());

            var missing = await Rest.SendAsync(_fixture.Http, "DELETE", $"/api/segments?id={segmentId}");
            Assert.Equal(404, missing.Status);
            Rest.AssertErrorEnvelope(missing, "not-found");
            segmentId = null;
        }
        finally
        {
            if (segmentId is not null)
            {
                await Rest.SendAsync(_fixture.Http, "DELETE", $"/api/segments?id={segmentId}");
            }

            await Rest.SendAsync(_fixture.Http, "DELETE", $"/api/queries?id={queryId}");
        }
    }

    /// <summary>
    /// Rule-tree validation, required fields and the saved-query reference are
    /// enforced with the documented validation envelope.
    /// </summary>
    [Fact]
    public async Task Validation_RejectsBadRuleTrees()
    {
        async Task<RestExchange> PostAsync(object body) =>
            await Rest.SendAsync(_fixture.Http, "POST", "/api/segments", body);

        var missingName = await PostAsync(new
        {
            ruleTree = new { include = Array.Empty<object>(), exclude = Array.Empty<object>() }
        });
        Assert.Equal(400, missingName.Status);
        Rest.AssertErrorEnvelope(missingName, "validation");

        var missingTree = await PostAsync(new { name = "No tree" });
        Assert.Equal(400, missingTree.Status);
        Rest.AssertErrorEnvelope(missingTree, "validation");

        var unknownKind = await PostAsync(new
        {
            name = "Bad kind",
            ruleTree = new { include = new[] { new { kind = "bogus", value = "/x" } }, exclude = Array.Empty<object>() }
        });
        Assert.Equal(400, unknownKind.Status);
        Rest.AssertErrorEnvelope(unknownKind, "validation");

        var badRegex = await PostAsync(new
        {
            name = "Bad regex",
            ruleTree = new { include = new[] { new { kind = "regex", value = "(" } }, exclude = Array.Empty<object>() }
        });
        Assert.Equal(400, badRegex.Status);
        Rest.AssertErrorEnvelope(badRegex, "validation");

        var badDepth = await PostAsync(new
        {
            name = "Bad depth",
            ruleTree = new { include = new[] { new { kind = "pathdepth", value = "two" } }, exclude = Array.Empty<object>() }
        });
        Assert.Equal(400, badDepth.Status);
        Rest.AssertErrorEnvelope(badDepth, "validation");

        var missingQuery = await PostAsync(new
        {
            name = "Missing query",
            ruleTree = new { include = Array.Empty<object>(), exclude = Array.Empty<object>() },
            savedQueryId = "999999"
        });
        Assert.Equal(400, missingQuery.Status);
        Rest.AssertErrorEnvelope(missingQuery, "validation");

        var missingId = await Rest.SendAsync(_fixture.Http, "PUT", "/api/segments", new { name = "No id" });
        Assert.Equal(400, missingId.Status);
        Rest.AssertErrorEnvelope(missingId, "validation");

        var unknownId = await Rest.SendAsync(_fixture.Http, "PUT", "/api/segments", new { id = "999999", name = "X" });
        Assert.Equal(404, unknownId.Status);
        Rest.AssertErrorEnvelope(unknownId, "not-found");
    }

    /// <summary>
    /// The frontend segment vocabulary mirrors the locked backend catalogs and
    /// the engine rule-kind enum byte for byte (the cross-layer lock the segment
    /// picker depends on).
    /// </summary>
    [Fact]
    public void SegmentRuleKindMirror_MatchesEngineVocabulary()
    {
        string mirror = File.ReadAllText(RepoPaths.FrontendSegmentsTs);

        var sourceKinds = ExtractConstArray(mirror, "SEGMENT_SOURCE_KIND_WIRE_VALUES");
        Assert.Equal(SegmentWireCatalog.SourceKinds, sourceKinds);

        var ruleKinds = ExtractConstArray(mirror, "SEGMENT_RULE_KIND_WIRE_VALUES");
        Assert.Equal(SegmentWireCatalog.RuleKinds, ruleKinds);
        Assert.Equal(
            Enum.GetValues<SegmentRuleKind>().Select(EnumWireNames.ToWireValue),
            ruleKinds);
        Assert.Contains("pathpattern", ruleKinds);
    }

    private async Task<long> CreateSyntheticAuditAsync(SqlRepository<AuditDto> audits)
    {
        var created = await audits.CreateAsync(new AuditDto(
            Id: 0,
            ProjectId: _fixture.ProjectId,
            ConfigurationId: _fixture.ConfigurationId,
            ConfigurationSnapshotJson: "{}",
            Status: AuditStatus.Completed,
            Phase: AuditPhase.Finished,
            StartedAt: DateTimeOffset.UtcNow,
            FinishedAt: DateTimeOffset.UtcNow,
            CountersJson: "{}",
            EngineVersion: "conformance-segment-wire",
            IsDeleted: false));
        return created.Id;
    }

    private static async Task<UrlRecordDto> CreateSyntheticUrlAsync(SqlRepository<UrlRecordDto> urls, long auditId, string path)
    {
        var url = $"http://conformance.invalid{path}";
        return await urls.CreateAsync(new UrlRecordDto(
            Id: 0,
            AuditId: auditId,
            CanonicalUrl: url,
            Host: "conformance.invalid",
            Path: path,
            Depth: path.Split('/', StringSplitOptions.RemoveEmptyEntries).Length,
            DiscoverySource.Seed,
            CrawlStatusClass.Success,
            FinalStatusCode: 200,
            RedirectTargetUrl: null,
            ContentType: "text/html",
            SizeBytes: 100,
            TimingJson: null,
            RobotsState.Unknown,
            IndexabilityFlags.None,
            IsIndexable: true));
    }

    /// <summary>Extracts the quoted strings of a frozen `export const NAME = [...] as const` array.</summary>
    private static string[] ExtractConstArray(string source, string constName)
    {
        int start = source.IndexOf($"export const {constName} = [", StringComparison.Ordinal);
        Assert.True(start >= 0, $"{constName} catalog is missing from segments.ts.");
        int end = source.IndexOf("] as const;", start, StringComparison.Ordinal);
        Assert.True(end > start, $"{constName} catalog is not frozen with 'as const'.");
        string block = source[start..end];
        return Regex.Matches(block, "'([^']*)'").Select(match => match.Groups[1].Value).ToArray();
    }
}
