using System.Text.Json;
using System.Text.Json.Nodes;
using CrawlForge.ContractConformance.Tests.Harness;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Data.Repositories;
using CrawlForge.Data.Sqlite;
using Xunit;

namespace CrawlForge.ContractConformance.Tests;

/// <summary>
/// WP-12-A1 (D-041/CR-032) robots-resilience configuration write-wire
/// conformance. The producer is the REAL configuration write path (POST/PUT
/// routes → real ConfigurationsController merge → real repository → the
/// EXISTING crawl_configurations.scope_rules_json behavior document, no schema
/// migration); the consumer is the REAL read route (GET → ToConfiguration →
/// wire). robotsPolicy and sitemapSeeds round-trip; an absent/null member
/// preserves the stored value; sibling behavior keys survive the shallow merge;
/// malformed values are validation envelopes.
/// </summary>
[Collection(LiveBackendCollection.Name)]
public sealed class RobotsPolicyWireConformanceTests
{
    private readonly LiveBackendFixture _fixture;

    /// <summary>Creates the suite over the shared live backend.</summary>
    /// <param name="fixture">Shared live-backend fixture.</param>
    public RobotsPolicyWireConformanceTests(LiveBackendFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task ConfigurationCreate_PersistsRobotsPolicyAndSitemapSeeds_RoundTripsThroughRealRoute()
    {
        var projectId = await CreateProjectAsync("WP-12-A1 robots create");
        long configurationId = 0;
        try
        {
            var create = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", new
            {
                name = "robots-create",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                robotsPolicy = "skip-host",
                sitemapSeeds = new[] { "http://127.0.0.1:47312/sitemap.xml", "http://127.0.0.1:47312/sitemap-pages.xml" },
            });
            Assert.Equal(201, create.Status);
            configurationId = long.Parse(create.Root.GetProperty("data").GetProperty("id").GetString()!);

            // Consumer: the real GET route projects the stored carriers back.
            var read = await Rest.GetDataAsync(_fixture.Http, $"/api/configurations/{configurationId}");
            Assert.Equal("skip-host", read.GetProperty("robotsPolicy").GetString());
            var seeds = read.GetProperty("sitemapSeeds");
            Assert.Equal(JsonValueKind.Array, seeds.ValueKind);
            Assert.Equal(
                new[] { "http://127.0.0.1:47312/sitemap.xml", "http://127.0.0.1:47312/sitemap-pages.xml" },
                seeds.EnumerateArray().Select(entry => entry.GetString()).ToArray());

            // Producer side: the carriers landed in the EXISTING behavior column
            // (no migration) under the shared member names, and sibling behavior
            // keys survived the merge.
            var behavior = await ReadStoredBehaviorAsync(configurationId);
            Assert.Equal("skip-host", behavior[CrawlBehaviourDocument.RobotsPolicy]!.GetValue<string>());
            Assert.Equal(2, behavior[CrawlBehaviourDocument.SitemapSeeds]!.AsArray().Count);
            Assert.True(behavior.ContainsKey("respectRobotsTxt"));
        }
        finally
        {
            await CleanupAsync(projectId, configurationId);
        }
    }

    [Fact]
    public async Task ConfigurationUpdate_ReplacesMembers_AndAbsentMemberPreservesStored()
    {
        var projectId = await CreateProjectAsync("WP-12-A1 robots update");
        long configurationId = 0;
        try
        {
            var create = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", new
            {
                name = "robots-update",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                robotsPolicy = "skip-host",
                sitemapSeeds = new[] { "http://127.0.0.1:47312/sitemap.xml" },
            });
            Assert.Equal(201, create.Status);
            configurationId = long.Parse(create.Root.GetProperty("data").GetProperty("id").GetString()!);

            // Present members replace the stored values (canonical wire tokens).
            var replace = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/configurations/{configurationId}", new
            {
                robotsPolicy = "CRAWL-AND-FLAG",
                sitemapSeeds = new[] { "http://127.0.0.1:47312/other-sitemap.xml" },
            });
            Assert.Equal(200, replace.Status);
            var read = await Rest.GetDataAsync(_fixture.Http, $"/api/configurations/{configurationId}");
            Assert.Equal("crawl-and-flag", read.GetProperty("robotsPolicy").GetString());
            Assert.Equal(
                new[] { "http://127.0.0.1:47312/other-sitemap.xml" },
                read.GetProperty("sitemapSeeds").EnumerateArray().Select(entry => entry.GetString()).ToArray());

            // An absent member preserves the stored value verbatim.
            var absent = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/configurations/{configurationId}", new
            {
                name = "robots-update",
            });
            Assert.Equal(200, absent.Status);
            read = await Rest.GetDataAsync(_fixture.Http, $"/api/configurations/{configurationId}");
            Assert.Equal("crawl-and-flag", read.GetProperty("robotsPolicy").GetString());
            Assert.Single(read.GetProperty("sitemapSeeds").EnumerateArray());

            // An explicit empty seed list clears the member (wire null = none).
            var cleared = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/configurations/{configurationId}", new
            {
                sitemapSeeds = Array.Empty<string>(),
            });
            Assert.Equal(200, cleared.Status);
            read = await Rest.GetDataAsync(_fixture.Http, $"/api/configurations/{configurationId}");
            Assert.Equal("crawl-and-flag", read.GetProperty("robotsPolicy").GetString());
            Assert.Equal(JsonValueKind.Null, read.GetProperty("sitemapSeeds").ValueKind);

            // Sibling behavior keys survive every merge.
            var behavior = await ReadStoredBehaviorAsync(configurationId);
            Assert.True(behavior.ContainsKey("respectRobotsTxt"));
            Assert.False(behavior.ContainsKey(CrawlBehaviourDocument.SitemapSeeds));
        }
        finally
        {
            await CleanupAsync(projectId, configurationId);
        }
    }

    [Fact]
    public async Task ConfigurationCreate_AbsentMembers_ProjectNullAndPreserveDefaults()
    {
        var projectId = await CreateProjectAsync("WP-12-A1 robots default");
        long configurationId = 0;
        try
        {
            var create = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", new
            {
                name = "robots-default",
                startUrls = new[] { "http://127.0.0.1:47312/" },
            });
            Assert.Equal(201, create.Status);
            configurationId = long.Parse(create.Root.GetProperty("data").GetProperty("id").GetString()!);

            // §4.4.1: absent = crawl-and-flag default; no sitemap seeds.
            var read = await Rest.GetDataAsync(_fixture.Http, $"/api/configurations/{configurationId}");
            Assert.Equal(JsonValueKind.Null, read.GetProperty("robotsPolicy").ValueKind);
            Assert.Equal(JsonValueKind.Null, read.GetProperty("sitemapSeeds").ValueKind);
            var behavior = await ReadStoredBehaviorAsync(configurationId);
            Assert.False(behavior.ContainsKey(CrawlBehaviourDocument.RobotsPolicy));
            Assert.False(behavior.ContainsKey(CrawlBehaviourDocument.SitemapSeeds));
        }
        finally
        {
            await CleanupAsync(projectId, configurationId);
        }
    }

    [Fact]
    public async Task InvalidRobotsPolicyOrSitemapSeeds_AreValidationErrors()
    {
        var projectId = await CreateProjectAsync("WP-12-A1 robots validation");
        long configurationId = 0;
        try
        {
            // Unknown policy token.
            var badPolicy = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", new
            {
                name = "robots-bad-policy",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                robotsPolicy = "sometimes",
            });
            Assert.Equal(400, badPolicy.Status);
            Assert.Equal("validation", badPolicy.Root.GetProperty("error").GetProperty("code").GetString());
            Assert.True(badPolicy.Root.GetProperty("error").GetProperty("fieldErrors").TryGetProperty("robotsPolicy", out _));

            // Non-absolute sitemap seed.
            var badSeed = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", new
            {
                name = "robots-bad-seed",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                sitemapSeeds = new[] { "not-a-url" },
            });
            Assert.Equal(400, badSeed.Status);
            Assert.True(badSeed.Root.GetProperty("error").GetProperty("fieldErrors").TryGetProperty("sitemapSeeds[0]", out _));

            // A valid create, then malformed values smuggled through the raw
            // scopeRules document are caught by the merged-document validation.
            var create = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", new
            {
                name = "robots-valid",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                robotsPolicy = "skip-host",
            });
            Assert.Equal(201, create.Status);
            configurationId = long.Parse(create.Root.GetProperty("data").GetProperty("id").GetString()!);

            var badDocument = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/configurations/{configurationId}", new
            {
                scopeRules = new { robotsPolicy = "bogus", sitemapSeeds = new[] { "ftp://example.test/sitemap.xml" } },
            });
            Assert.Equal(400, badDocument.Status);
            var fieldErrors = badDocument.Root.GetProperty("error").GetProperty("fieldErrors");
            Assert.True(fieldErrors.TryGetProperty("robotsPolicy", out _));
            Assert.True(fieldErrors.TryGetProperty("sitemapSeeds[0]", out _));

            // The rejected update left the stored document unchanged.
            var read = await Rest.GetDataAsync(_fixture.Http, $"/api/configurations/{configurationId}");
            Assert.Equal("skip-host", read.GetProperty("robotsPolicy").GetString());
        }
        finally
        {
            await CleanupAsync(projectId, configurationId);
        }
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    private async Task<long> CreateProjectAsync(string name)
    {
        var create = await Rest.SendAsync(_fixture.Http, "POST", "/api/projects", new { name });
        Assert.Equal(201, create.Status);
        return long.Parse(create.Root.GetProperty("data").GetProperty("id").GetString()!);
    }

    private async Task<JsonObject> ReadStoredBehaviorAsync(long configurationId)
    {
        using var provider = new SqliteDbProvider(new SqliteProviderOptions { DatabasePath = _fixture.DbPath });
        var configurations = new SqlRepository<CrawlConfigurationDto>(provider);
        var stored = await configurations.GetByIdAsync(configurationId);
        Assert.NotNull(stored!.ScopeRulesJson);
        return JsonNode.Parse(stored.ScopeRulesJson!)!.AsObject();
    }

    private async Task CleanupAsync(long projectId, long configurationId)
    {
        if (configurationId != 0)
        {
            await Rest.SendAsync(_fixture.Http, "DELETE", $"/api/configurations/{configurationId}");
        }

        await Rest.SendAsync(_fixture.Http, "DELETE", $"/api/projects/{projectId}");
    }
}
