using System.Text.Json;
using CrawlForge.ContractConformance.Tests.Harness;
using CrawlForge.Contracts.Entities;
using CrawlForge.Data.Repositories;
using CrawlForge.Data.Sqlite;
using Xunit;

namespace CrawlForge.ContractConformance.Tests;

/// <summary>
/// WP-10-A3 (D-027) consent beacon-pattern write-wire conformance. The producer
/// is the REAL configuration/project write path (POST/PUT routes → real
/// ProjectWireMapper.ApplyExtensions → real repository → existing
/// BeaconPatternsJson column, no schema migration); the consumer is the REAL
/// read route (GET → ToConsent → wire). Pattern content round-trips; an absent
/// member preserves the stored value; the two existing bools keep their
/// semantics. This is the write path the fixture consent-banner proof uses to
/// carry beaconPatternsJson into a live js audit.
/// </summary>
[Collection(LiveBackendCollection.Name)]
public sealed class ConsentBeaconWireConformanceTests
{
    private readonly LiveBackendFixture _fixture;

    /// <summary>Creates the suite over the shared live backend.</summary>
    /// <param name="fixture">Shared live-backend fixture.</param>
    public ConsentBeaconWireConformanceTests(LiveBackendFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task ConfigurationCreate_PersistsBeaconPatternContent_RoundTripsThroughRealRoute()
    {
        var projectId = await CreateProjectAsync("WP-10-A3 beacon create");
        long configurationId = 0;
        try
        {
            var create = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", new
            {
                name = "beacon-create",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                consent = new
                {
                    consentModeV2Enabled = true,
                    beaconDetectionEnabled = true,
                    beaconPatterns = new[]
                    {
                        new { name = "fixture-tag", pattern = "/collect?ev=page_view", target = "network" },
                    },
                },
            });
            Assert.Equal(201, create.Status);
            configurationId = long.Parse(create.Root.GetProperty("data").GetProperty("id").GetString()!);

            // Consumer: the real GET route projects the stored content back.
            var read = await Rest.GetDataAsync(_fixture.Http, $"/api/configurations/{configurationId}");
            var patterns = read.GetProperty("consent").GetProperty("beaconPatterns");
            Assert.Equal(JsonValueKind.Array, patterns.ValueKind);
            var entry = Assert.Single(patterns.EnumerateArray());
            Assert.Equal("fixture-tag", entry.GetProperty("name").GetString());
            Assert.Equal("/collect?ev=page_view", entry.GetProperty("pattern").GetString());
            Assert.Equal("network", entry.GetProperty("target").GetString());
            Assert.True(read.GetProperty("consent").GetProperty("consentModeV2Enabled").GetBoolean());
            Assert.True(read.GetProperty("consent").GetProperty("beaconDetectionEnabled").GetBoolean());

            // Producer side: the content landed in the EXISTING column (no migration).
            using var provider = new SqliteDbProvider(new SqliteProviderOptions { DatabasePath = _fixture.DbPath });
            var configurations = new SqlRepository<CrawlConfigurationDto>(provider);
            var stored = await configurations.GetByIdAsync(configurationId);
            Assert.NotNull(stored!.BeaconPatternsJson);
            Assert.Contains("fixture-tag", stored.BeaconPatternsJson!, StringComparison.Ordinal);
        }
        finally
        {
            await CleanupAsync(projectId, configurationId);
        }
    }

    [Fact]
    public async Task ConfigurationUpdate_ReplacesContent_AndAbsentMemberPreservesStored()
    {
        var projectId = await CreateProjectAsync("WP-10-A3 beacon update");
        long configurationId = 0;
        try
        {
            var create = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", new
            {
                name = "beacon-update",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                consent = new
                {
                    consentModeV2Enabled = true,
                    beaconDetectionEnabled = true,
                    beaconPatterns = new[] { new { name = "first", pattern = "/first", target = "network" } },
                },
            });
            Assert.Equal(201, create.Status);
            configurationId = long.Parse(create.Root.GetProperty("data").GetProperty("id").GetString()!);

            // A present member REPLACES the stored content.
            var replace = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/configurations/{configurationId}", new
            {
                name = "beacon-update",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                consent = new
                {
                    consentModeV2Enabled = true,
                    beaconDetectionEnabled = true,
                    beaconPatterns = new[] { new { name = "second", pattern = "/second", target = "network" } },
                },
            });
            Assert.Equal(200, replace.Status);
            Assert.Equal("second", await ReadFirstPatternNameAsync(configurationId));

            // An absent consent member preserves the stored content.
            var absentConsent = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/configurations/{configurationId}", new
            {
                name = "beacon-update",
                startUrls = new[] { "http://127.0.0.1:47312/" },
            });
            Assert.Equal(200, absentConsent.Status);
            Assert.Equal("second", await ReadFirstPatternNameAsync(configurationId));

            // A present consent member WITHOUT beaconPatterns preserves content
            // (the prior beaconDetectionEnabled semantics are unchanged).
            var absentPatterns = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/configurations/{configurationId}", new
            {
                name = "beacon-update",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                consent = new { consentModeV2Enabled = true, beaconDetectionEnabled = true },
            });
            Assert.Equal(200, absentPatterns.Status);
            Assert.Equal("second", await ReadFirstPatternNameAsync(configurationId));

            // An empty array clears the content (column present, no patterns).
            var clear = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/configurations/{configurationId}", new
            {
                name = "beacon-update",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                consent = new { consentModeV2Enabled = true, beaconDetectionEnabled = true, beaconPatterns = Array.Empty<object>() },
            });
            Assert.Equal(200, clear.Status);
            var read = await Rest.GetDataAsync(_fixture.Http, $"/api/configurations/{configurationId}");
            Assert.Equal(JsonValueKind.Array, read.GetProperty("consent").GetProperty("beaconPatterns").ValueKind);
            Assert.Empty(read.GetProperty("consent").GetProperty("beaconPatterns").EnumerateArray());
        }
        finally
        {
            await CleanupAsync(projectId, configurationId);
        }
    }

    [Fact]
    public async Task ProjectUpdate_PersistsBeaconPatternContent_RoundTripsThroughRealRoute()
    {
        var projectId = await CreateProjectAsync("WP-10-A3 beacon project");
        try
        {
            var update = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/projects/{projectId}", new
            {
                name = "WP-10-A3 beacon project",
                consent = new
                {
                    consentModeV2Enabled = true,
                    beaconDetectionEnabled = true,
                    beaconPatterns = new[] { new { name = "project-tag", pattern = "/collect", target = "network" } },
                },
            });
            Assert.Equal(200, update.Status);

            var read = await Rest.GetDataAsync(_fixture.Http, $"/api/projects/{projectId}");
            var entry = Assert.Single(read.GetProperty("consent").GetProperty("beaconPatterns").EnumerateArray());
            Assert.Equal("project-tag", entry.GetProperty("name").GetString());
            Assert.Equal("/collect", entry.GetProperty("pattern").GetString());
            Assert.Equal("network", entry.GetProperty("target").GetString());
        }
        finally
        {
            await Rest.SendAsync(_fixture.Http, "DELETE", $"/api/projects/{projectId}");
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

    private async Task<string?> ReadFirstPatternNameAsync(long configurationId)
    {
        var read = await Rest.GetDataAsync(_fixture.Http, $"/api/configurations/{configurationId}");
        var patterns = read.GetProperty("consent").GetProperty("beaconPatterns");
        Assert.Equal(JsonValueKind.Array, patterns.ValueKind);
        return Assert.Single(patterns.EnumerateArray()).GetProperty("name").GetString();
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