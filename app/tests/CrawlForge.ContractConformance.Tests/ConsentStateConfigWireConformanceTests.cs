using System.Text.Json;
using CrawlForge.ContractConformance.Tests.Harness;
using CrawlForge.Contracts.Entities;
using CrawlForge.Data.Repositories;
using CrawlForge.Data.Sqlite;
using Xunit;

namespace CrawlForge.ContractConformance.Tests;

/// <summary>
/// WP-11-A2 (D-029) consent-state write-wire conformance. The producer is the REAL
/// configuration/project write path (POST/PUT routes → real ProjectWireMapper.
/// ApplyExtensions → real repository → the NEW schema-v7 consent_states_json column
/// on BOTH parents); the consumer is the REAL read route (GET → ToConsent → wire).
/// Definitions round-trip; an absent OR null member PRESERVES the stored value
/// (differs from beaconPatterns null-clears); invalid states are a validation
/// envelope; and beacon_patterns_json is untouched (the locked array consumed by
/// MarTechOptions.ParseBeacons coexists independently). startUrls is required on
/// configuration create (A3 fix a8c9a7c).
/// </summary>
[Collection(LiveBackendCollection.Name)]
public sealed class ConsentStateConfigWireConformanceTests
{
    private readonly LiveBackendFixture _fixture;

    /// <summary>Creates the suite over the shared live backend.</summary>
    /// <param name="fixture">Shared live-backend fixture.</param>
    public ConsentStateConfigWireConformanceTests(LiveBackendFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task ConfigurationCreate_PersistsConsentStates_RoundTripsThroughRealRoute()
    {
        var projectId = await CreateProjectAsync("WP-11-A2 consent create");
        long configurationId = 0;
        try
        {
            var create = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", new
            {
                name = "consent-create",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                consent = new
                {
                    consentModeV2Enabled = false,
                    beaconDetectionEnabled = false,
                    consentStates = new
                    {
                        states = new[] { "none", "accepted", "rejected" },
                        platformSelectors = new[]
                        {
                            new { platform = "Cookiebot", acceptSelector = "#accept", rejectSelector = "#reject" },
                        },
                        sampleSize = 20,
                        sampleEveryUrl = false,
                    },
                },
            });
            Assert.Equal(201, create.Status);
            configurationId = long.Parse(create.Root.GetProperty("data").GetProperty("id").GetString()!);

            // Consumer: the real GET route projects the stored definitions back.
            var read = await Rest.GetDataAsync(_fixture.Http, $"/api/configurations/{configurationId}");
            var states = read.GetProperty("consent").GetProperty("consentStates");
            Assert.Equal(JsonValueKind.Array, states.GetProperty("states").ValueKind);
            Assert.Equal(
                new[] { "none", "accepted", "rejected" },
                states.GetProperty("states").EnumerateArray().Select(e => e.GetString()).ToArray());
            Assert.Equal(20, states.GetProperty("sampleSize").GetInt32());
            Assert.False(states.GetProperty("sampleEveryUrl").GetBoolean());
            var selector = Assert.Single(states.GetProperty("platformSelectors").EnumerateArray());
            Assert.Equal("Cookiebot", selector.GetProperty("platform").GetString());
            Assert.Equal("#accept", selector.GetProperty("acceptSelector").GetString());
            Assert.Equal("#reject", selector.GetProperty("rejectSelector").GetString());

            // Producer side: the definitions landed in the NEW schema-v7 column.
            using var provider = new SqliteDbProvider(new SqliteProviderOptions { DatabasePath = _fixture.DbPath });
            var configurations = new SqlRepository<CrawlConfigurationDto>(provider);
            var stored = await configurations.GetByIdAsync(configurationId);
            Assert.NotNull(stored!.ConsentStatesJson);
            Assert.Contains("accepted", stored.ConsentStatesJson!, StringComparison.Ordinal);
            Assert.Contains("Cookiebot", stored.ConsentStatesJson!, StringComparison.Ordinal);
        }
        finally
        {
            await CleanupAsync(projectId, configurationId);
        }
    }

    [Fact]
    public async Task ConfigurationUpdate_ReplacesConsentStates_AndAbsentOrNullPreservesStored()
    {
        var projectId = await CreateProjectAsync("WP-11-A2 consent update");
        long configurationId = 0;
        try
        {
            var create = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", new
            {
                name = "consent-update",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                consent = new
                {
                    consentModeV2Enabled = false,
                    beaconDetectionEnabled = false,
                    consentStates = new { states = new[] { "none", "accepted" } },
                },
            });
            Assert.Equal(201, create.Status);
            configurationId = long.Parse(create.Root.GetProperty("data").GetProperty("id").GetString()!);

            // A present member REPLACES the stored definitions.
            var replace = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/configurations/{configurationId}", new
            {
                name = "consent-update",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                consent = new
                {
                    consentModeV2Enabled = false,
                    beaconDetectionEnabled = false,
                    consentStates = new { states = new[] { "rejected" }, sampleSize = 5 },
                },
            });
            Assert.Equal(200, replace.Status);
            Assert.Equal(new[] { "rejected" }, await ReadStatesAsync(configurationId));

            // An absent consent member preserves the stored definitions.
            var absentConsent = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/configurations/{configurationId}", new
            {
                name = "consent-update",
                startUrls = new[] { "http://127.0.0.1:47312/" },
            });
            Assert.Equal(200, absentConsent.Status);
            Assert.Equal(new[] { "rejected" }, await ReadStatesAsync(configurationId));

            // A present consent member WITHOUT consentStates preserves them.
            var absentStates = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/configurations/{configurationId}", new
            {
                name = "consent-update",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                consent = new { consentModeV2Enabled = false, beaconDetectionEnabled = false },
            });
            Assert.Equal(200, absentStates.Status);
            Assert.Equal(new[] { "rejected" }, await ReadStatesAsync(configurationId));

            // A NULL consentStates member PRESERVES the stored definitions — the
            // D-029 carrier semantics (unlike beaconPatterns, where null clears).
            var nullStates = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/configurations/{configurationId}", new
            {
                name = "consent-update",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                consent = new { consentModeV2Enabled = false, beaconDetectionEnabled = false, consentStates = (object?)null },
            });
            Assert.Equal(200, nullStates.Status);
            Assert.Equal(new[] { "rejected" }, await ReadStatesAsync(configurationId));

            using var provider = new SqliteDbProvider(new SqliteProviderOptions { DatabasePath = _fixture.DbPath });
            var stored = await new SqlRepository<CrawlConfigurationDto>(provider).GetByIdAsync(configurationId);
            Assert.NotNull(stored!.ConsentStatesJson);
            Assert.Contains("rejected", stored.ConsentStatesJson!, StringComparison.Ordinal);
        }
        finally
        {
            await CleanupAsync(projectId, configurationId);
        }
    }

    [Fact]
    public async Task ProjectUpdate_PersistsConsentStates_RoundTripsThroughRealRoute()
    {
        var projectId = await CreateProjectAsync("WP-11-A2 consent project");
        try
        {
            var update = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/projects/{projectId}", new
            {
                name = "WP-11-A2 consent project",
                consent = new
                {
                    consentModeV2Enabled = false,
                    beaconDetectionEnabled = false,
                    consentStates = new
                    {
                        states = new[] { "accepted", "rejected" },
                        sampleEveryUrl = true,
                    },
                },
            });
            Assert.Equal(200, update.Status);

            var read = await Rest.GetDataAsync(_fixture.Http, $"/api/projects/{projectId}");
            var states = read.GetProperty("consent").GetProperty("consentStates");
            Assert.Equal(
                new[] { "accepted", "rejected" },
                states.GetProperty("states").EnumerateArray().Select(e => e.GetString()).ToArray());
            Assert.True(states.GetProperty("sampleEveryUrl").GetBoolean());

            // The project parent carries its own schema-v7 column.
            using var provider = new SqliteDbProvider(new SqliteProviderOptions { DatabasePath = _fixture.DbPath });
            var stored = await new SqlRepository<ProjectDto>(provider).GetByIdAsync(projectId);
            Assert.NotNull(stored!.ConsentStatesJson);
            Assert.Contains("accepted", stored.ConsentStatesJson!, StringComparison.Ordinal);

            // An absent consent member on a later PUT preserves the definitions.
            var preserve = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/projects/{projectId}", new
            {
                name = "WP-11-A2 consent project",
            });
            Assert.Equal(200, preserve.Status);
            var reread = await Rest.GetDataAsync(_fixture.Http, $"/api/projects/{projectId}");
            Assert.Equal(
                new[] { "accepted", "rejected" },
                reread.GetProperty("consent").GetProperty("consentStates").GetProperty("states")
                    .EnumerateArray().Select(e => e.GetString()).ToArray());
        }
        finally
        {
            await Rest.SendAsync(_fixture.Http, "DELETE", $"/api/projects/{projectId}");
        }
    }

    [Fact]
    public async Task ConfigurationCreate_RejectsInvalidConsentStates()
    {
        var projectId = await CreateProjectAsync("WP-11-A2 consent invalid");
        try
        {
            // An unknown state token is a validation envelope.
            var badToken = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", new
            {
                name = "consent-bad-token",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                consent = new
                {
                    consentModeV2Enabled = false,
                    beaconDetectionEnabled = false,
                    consentStates = new { states = new[] { "dismissed" } },
                },
            });
            Assert.Equal(400, badToken.Status);
            Assert.Equal("validation", badToken.Root.GetProperty("error").GetProperty("code").GetString());
            Assert.True(badToken.Root.GetProperty("error").GetProperty("fieldErrors")
                .TryGetProperty("consent.consentStates.states[0]", out _));

            // An empty state selection is rejected.
            var emptyStates = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", new
            {
                name = "consent-empty",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                consent = new
                {
                    consentModeV2Enabled = false,
                    beaconDetectionEnabled = false,
                    consentStates = new { states = Array.Empty<string>() },
                },
            });
            Assert.Equal(400, emptyStates.Status);
            Assert.True(emptyStates.Root.GetProperty("error").GetProperty("fieldErrors")
                .TryGetProperty("consent.consentStates.states", out _));

            // A non-positive sampling cap is rejected.
            var badSample = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", new
            {
                name = "consent-bad-sample",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                consent = new
                {
                    consentModeV2Enabled = false,
                    beaconDetectionEnabled = false,
                    consentStates = new { states = new[] { "accepted" }, sampleSize = 0 },
                },
            });
            Assert.Equal(400, badSample.Status);
            Assert.True(badSample.Root.GetProperty("error").GetProperty("fieldErrors")
                .TryGetProperty("consent.consentStates.sampleSize", out _));
        }
        finally
        {
            await Rest.SendAsync(_fixture.Http, "DELETE", $"/api/projects/{projectId}");
        }
    }

    [Fact]
    public async Task ProjectUpdate_RejectsInvalidConsentStates_AndPreservesStored()
    {
        var projectId = await CreateProjectAsync("WP-11-A2 consent project invalid");
        try
        {
            var valid = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/projects/{projectId}", new
            {
                name = "WP-11-A2 consent project invalid",
                consent = new
                {
                    consentModeV2Enabled = false,
                    beaconDetectionEnabled = false,
                    consentStates = new { states = new[] { "none" } },
                },
            });
            Assert.Equal(200, valid.Status);

            var invalid = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/projects/{projectId}", new
            {
                name = "WP-11-A2 consent project invalid",
                consent = new
                {
                    consentModeV2Enabled = false,
                    beaconDetectionEnabled = false,
                    consentStates = new { states = new[] { "bogus" } },
                },
            });
            Assert.Equal(400, invalid.Status);
            Assert.True(invalid.Root.GetProperty("error").GetProperty("fieldErrors")
                .TryGetProperty("consent.consentStates.states[0]", out _));

            // The rejected update left the stored definitions unchanged.
            var read = await Rest.GetDataAsync(_fixture.Http, $"/api/projects/{projectId}");
            Assert.Equal(
                new[] { "none" },
                read.GetProperty("consent").GetProperty("consentStates").GetProperty("states")
                    .EnumerateArray().Select(e => e.GetString()).ToArray());
        }
        finally
        {
            await Rest.SendAsync(_fixture.Http, "DELETE", $"/api/projects/{projectId}");
        }
    }

    [Fact]
    public async Task BeaconPatternsAndConsentStates_CoexistIndependently()
    {
        var projectId = await CreateProjectAsync("WP-11-A2 consent coexist");
        long configurationId = 0;
        try
        {
            // Both carriers populated on create: the locked beacon array AND the
            // new consent-state document land in their OWN columns.
            var create = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", new
            {
                name = "consent-coexist",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                consent = new
                {
                    consentModeV2Enabled = true,
                    beaconDetectionEnabled = true,
                    beaconPatterns = new[] { new { name = "fixture-tag", pattern = "/collect", target = "network" } },
                    consentStates = new { states = new[] { "accepted" } },
                },
            });
            Assert.Equal(201, create.Status);
            configurationId = long.Parse(create.Root.GetProperty("data").GetProperty("id").GetString()!);

            using var provider = new SqliteDbProvider(new SqliteProviderOptions { DatabasePath = _fixture.DbPath });
            var configurations = new SqlRepository<CrawlConfigurationDto>(provider);
            var stored = await configurations.GetByIdAsync(configurationId);
            Assert.NotNull(stored!.BeaconPatternsJson);
            Assert.Contains("fixture-tag", stored.BeaconPatternsJson!, StringComparison.Ordinal);
            Assert.NotNull(stored.ConsentStatesJson);
            Assert.Contains("accepted", stored.ConsentStatesJson!, StringComparison.Ordinal);

            // Updating consentStates (without a beaconPatterns member) leaves the
            // locked beacon array untouched.
            var update = await Rest.SendAsync(_fixture.Http, "PUT", $"/api/configurations/{configurationId}", new
            {
                name = "consent-coexist",
                startUrls = new[] { "http://127.0.0.1:47312/" },
                consent = new
                {
                    consentModeV2Enabled = true,
                    beaconDetectionEnabled = true,
                    consentStates = new { states = new[] { "rejected" } },
                },
            });
            Assert.Equal(200, update.Status);

            var after = await configurations.GetByIdAsync(configurationId);
            Assert.Contains("rejected", after!.ConsentStatesJson!, StringComparison.Ordinal);
            Assert.Contains("fixture-tag", after.BeaconPatternsJson!, StringComparison.Ordinal);

            var read = await Rest.GetDataAsync(_fixture.Http, $"/api/configurations/{configurationId}");
            Assert.Equal("fixture-tag", Assert.Single(read.GetProperty("consent").GetProperty("beaconPatterns").EnumerateArray())
                .GetProperty("name").GetString());
            Assert.Equal(
                new[] { "rejected" },
                read.GetProperty("consent").GetProperty("consentStates").GetProperty("states")
                    .EnumerateArray().Select(e => e.GetString()).ToArray());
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

    private async Task<string?[]> ReadStatesAsync(long configurationId)
    {
        var read = await Rest.GetDataAsync(_fixture.Http, $"/api/configurations/{configurationId}");
        return read.GetProperty("consent").GetProperty("consentStates").GetProperty("states")
            .EnumerateArray().Select(e => e.GetString()).ToArray();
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
