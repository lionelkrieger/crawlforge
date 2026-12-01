using System.Text.Json;
using System.Text.Json.Nodes;
using CrawlForge.ContractConformance.Tests.Harness;
using CrawlForge.Contracts.Entities;
using CrawlForge.Data.Repositories;
using CrawlForge.Data.Sqlite;
using Xunit;

namespace CrawlForge.ContractConformance.Tests;

/// <summary>
/// WP-11-A1 (D-028 R4) site-type configuration write-wire conformance. The
/// producer is the REAL configuration write path (POST/PUT routes → real
/// ProjectWireMapper.ApplyExtensions → real repository → the EXISTING
/// crawl_configurations.scope_rules_json behavior document, no schema migration);
/// the consumer is the REAL read route (GET → ToConfiguration → wire). Hash-route
/// mode and click-discovery settings round-trip; an absent/null member preserves
/// the stored value; sibling behavior keys survive the shallow merge.
/// <para>
/// These carriers are configuration-scoped: ProjectDto has no behavior-document
/// column, so PUT /api/projects/{id} does not carry them (the project-level
/// round-trip in the brief belongs to the consent-state carrier, which is on hold
/// pending the owner's column ruling). The click-discovery PRODUCER is WP-11-02/05;
/// this suite proves the configuration carrier only.
/// </para>
/// </summary>
[Collection(LiveBackendCollection.Name)]
public sealed class SiteTypeConfigWireConformanceTests
{
    private readonly LiveBackendFixture _fixture;

    /// <summary>Creates the suite over the shared live backend.</summary>
    /// <param name="fixture">Shared live-backend fixture.</param>
    public SiteTypeConfigWireConformanceTests(LiveBackendFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task ConfigurationCreate_PersistsSiteTypeCarriers_RoundTripsThroughRealRoute()
    {
        var projectId = await CreateProjectAsync("WP-11-A1 site-type create");
        long configurationId = 0;
        try
        {
            var create = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", new
            {
                name = "site-type-create",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                hashRouteMode = true,
                clickDiscovery = new
                {
                    enabled = true,
                    perPageClickBudget = 25,
                    safetyExclusions = new[] { "logout", "place bet", "checkout" },
                },
            });
            Assert.Equal(201, create.Status);
            configurationId = long.Parse(create.Root.GetProperty("data").GetProperty("id").GetString()!);

            // Consumer: the real GET route projects the stored carriers back.
            var read = await Rest.GetDataAsync(_fixture.Http, $"/api/configurations/{configurationId}");
            Assert.True(read.GetProperty("hashRouteMode").GetBoolean());
            var click = read.GetProperty("clickDiscovery");
            Assert.True(click.GetProperty("enabled").GetBoolean());
            Assert.Equal(25, click.GetProperty("perPageClickBudget").GetInt32());
            var exclusions = click.GetProperty("safetyExclusions");
            Assert.Equal(JsonValueKind.Array, exclusions.ValueKind);
            Assert.Contains("place bet", exclusions.EnumerateArray().Select(e => e.GetString()));

            // Producer side: the carriers landed in the EXISTING behavior column
            // (no migration), and the sibling behavior key survived the merge.
            var behavior = await ReadStoredBehaviorAsync(configurationId);
            Assert.True(behavior["hashRouteMode"]!.GetValue<bool>());
            Assert.True(behavior["clickDiscovery"]!["enabled"]!.GetValue<bool>());
            Assert.True(behavior.ContainsKey("respectRobotsTxt"));
        }
        finally
        {
            await CleanupAsync(projectId, configurationId);
        }
    }

    [Fact]
    public async Task ConfigurationUpdate_ReplacesCarriers_AndAbsentMemberPreservesStored()
    {
        var projectId = await CreateProjectAsync("WP-11-A1 site-type update");
        long configurationId = 0;
        try
        {
            var create = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", new
            {
                name = "site-type-update",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                hashRouteMode = true,
                clickDiscovery = new { enabled = true, perPageClickBudget = 25, safetyExclusions = new[] { "logout" } },
            });
            Assert.Equal(201, create.Status);
            configurationId = long.Parse(create.Root.GetProperty("data").GetProperty("id").GetString()!);

            // A present member REPLACES the stored document (absent knobs take defaults).
            var replace = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/configurations/{configurationId}", new
            {
                name = "site-type-update",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                hashRouteMode = false,
                clickDiscovery = new { enabled = false, perPageClickBudget = 5 },
            });
            Assert.Equal(200, replace.Status);
            var read = await Rest.GetDataAsync(_fixture.Http, $"/api/configurations/{configurationId}");
            Assert.False(read.GetProperty("hashRouteMode").GetBoolean());
            Assert.False(read.GetProperty("clickDiscovery").GetProperty("enabled").GetBoolean());
            Assert.Equal(5, read.GetProperty("clickDiscovery").GetProperty("perPageClickBudget").GetInt32());
            // The omitted safetyExclusions knob is null (engine default), not the old list.
            Assert.Equal(JsonValueKind.Null, read.GetProperty("clickDiscovery").GetProperty("safetyExclusions").ValueKind);

            // An absent member preserves the stored value verbatim.
            var absent = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/configurations/{configurationId}", new
            {
                name = "site-type-update",
                startUrls = new[] { "http://127.0.0.1:47312/" },
            });
            Assert.Equal(200, absent.Status);
            read = await Rest.GetDataAsync(_fixture.Http, $"/api/configurations/{configurationId}");
            Assert.False(read.GetProperty("hashRouteMode").GetBoolean());
            Assert.Equal(5, read.GetProperty("clickDiscovery").GetProperty("perPageClickBudget").GetInt32());

            // Updating only hashRouteMode preserves the click-discovery document.
            var hashOnly = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/configurations/{configurationId}", new
            {
                name = "site-type-update",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                hashRouteMode = true,
            });
            Assert.Equal(200, hashOnly.Status);
            read = await Rest.GetDataAsync(_fixture.Http, $"/api/configurations/{configurationId}");
            Assert.True(read.GetProperty("hashRouteMode").GetBoolean());
            Assert.Equal(5, read.GetProperty("clickDiscovery").GetProperty("perPageClickBudget").GetInt32());

            // Sibling behavior keys survive every merge.
            var behavior = await ReadStoredBehaviorAsync(configurationId);
            Assert.True(behavior.ContainsKey("respectRobotsTxt"));
        }
        finally
        {
            await CleanupAsync(projectId, configurationId);
        }
    }

    [Fact]
    public async Task ConfigurationCreate_AbsentCarriers_ProjectNull_DefaultOff()
    {
        var projectId = await CreateProjectAsync("WP-11-A1 site-type default");
        long configurationId = 0;
        try
        {
            var create = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", new
            {
                name = "site-type-default",
                startUrls = new[] { "http://127.0.0.1:47312/" },
            });
            Assert.Equal(201, create.Status);
            configurationId = long.Parse(create.Root.GetProperty("data").GetProperty("id").GetString()!);

            // §7.19: hash-route mode defaults off; absent carriers project null.
            var read = await Rest.GetDataAsync(_fixture.Http, $"/api/configurations/{configurationId}");
            Assert.Equal(JsonValueKind.Null, read.GetProperty("hashRouteMode").ValueKind);
            Assert.Equal(JsonValueKind.Null, read.GetProperty("clickDiscovery").ValueKind);
        }
        finally
        {
            await CleanupAsync(projectId, configurationId);
        }
    }

    [Fact]
    public async Task ClickDiscovery_InvalidSettings_AreValidationErrors()
    {
        var projectId = await CreateProjectAsync("WP-11-A1 site-type validation");
        long configurationId = 0;
        try
        {
            // Create with a non-positive budget is a validation envelope.
            var badCreate = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", new
            {
                name = "site-type-bad",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                clickDiscovery = new { enabled = true, perPageClickBudget = 0 },
            });
            Assert.Equal(400, badCreate.Status);
            Assert.Equal("validation", badCreate.Root.GetProperty("error").GetProperty("code").GetString());
            Assert.True(badCreate.Root.GetProperty("error").GetProperty("fieldErrors")
                .TryGetProperty("clickDiscovery.perPageClickBudget", out _));

            // A valid create, then an update with an empty exclusion entry.
            var create = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", new
            {
                name = "site-type-valid",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                clickDiscovery = new { enabled = true, perPageClickBudget = 10 },
            });
            Assert.Equal(201, create.Status);
            configurationId = long.Parse(create.Root.GetProperty("data").GetProperty("id").GetString()!);

            var badUpdate = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/configurations/{configurationId}", new
            {
                name = "site-type-valid",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                clickDiscovery = new { enabled = true, perPageClickBudget = 10, safetyExclusions = new[] { "  " } },
            });
            Assert.Equal(400, badUpdate.Status);
            Assert.True(badUpdate.Root.GetProperty("error").GetProperty("fieldErrors")
                .TryGetProperty("clickDiscovery.safetyExclusions[0]", out _));

            // The rejected update left the stored document unchanged.
            var read = await Rest.GetDataAsync(_fixture.Http, $"/api/configurations/{configurationId}");
            Assert.Equal(10, read.GetProperty("clickDiscovery").GetProperty("perPageClickBudget").GetInt32());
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
