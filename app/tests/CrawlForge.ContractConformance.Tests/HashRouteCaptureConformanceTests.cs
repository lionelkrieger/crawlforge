using System.Text.Json;
using CrawlForge.ContractConformance.Tests.Harness;
using Xunit;

namespace CrawlForge.ContractConformance.Tests;

/// <summary>
/// WP-11-05 F (D-031 D1/D3): hash-route capture conformance through REAL REST,
/// no mocks. With <c>hashRouteMode</c> on, the real canonicalizer
/// (<c>PreserveHashRouteFragments</c>, WP-11-05 D) keeps <c>#/</c> and <c>#!/</c>
/// route fragments, so the hash-routed fixture app produces URL rows whose
/// canonicalUrl carries the fragment, read back through the real GET urls route;
/// the always-on <c>SiteTypeRuleAnalyzer</c> raises spa.hash-route through the real
/// GET findings route. With the carrier absent (default off) fragments are
/// discarded and no fragment-bearing rows appear — the §7.19 baseline.
/// </summary>
[Collection(LiveBackendCollection.Name)]
public sealed class HashRouteCaptureConformanceTests
{
    private readonly LiveBackendFixture _fixture;

    /// <summary>Creates the suite over the shared live backend.</summary>
    /// <param name="fixture">Shared live-backend fixture.</param>
    public HashRouteCaptureConformanceTests(LiveBackendFixture fixture) => _fixture = fixture;

    /// <summary>hashRouteMode on: fragment-bearing URL rows + spa.hash-route on the wire.</summary>
    [Fact]
    public async Task HashRouteModeOn_PreservesFragmentUrlRows_ThroughRealRest()
    {
        var projectId = await CreateProjectAsync("WP-11-05 hash-route on");
        long configurationId = 0;
        long auditId = 0;
        try
        {
            configurationId = await CreateJsConfigurationAsync(projectId, "hash-route-on",
                [FixtureSite.BaseUrl + "/hash-app/"], hashRouteMode: true);

            auditId = await StartAuditAsync(configurationId, maxUrls: 15, maxDepth: 2);
            await _fixture.WaitForTerminalAsync(auditId, TimeSpan.FromSeconds(180));

            var urls = await Rest.GetDataAsync(_fixture.Http, $"/api/audits/{auditId}/urls?limit=500");
            Assert.Equal(JsonValueKind.Array, urls.ValueKind);
            var hashRows = urls.EnumerateArray()
                .Where(row => (row.GetProperty("canonicalUrl").GetString() ?? "").Contains('#', StringComparison.Ordinal))
                .ToList();

            // D-031: the hash routes survive canonicalization as distinct URL rows.
            Assert.NotEmpty(hashRows);
            Assert.Contains(hashRows,
                row => row.GetProperty("canonicalUrl").GetString()!.Contains("#/products", StringComparison.Ordinal));

            // The always-on site-type producer raises the hash-route finding on the wire.
            var findings = await Rest.GetDataAsync(_fixture.Http, $"/api/audits/{auditId}/findings?limit=1000");
            Assert.Contains(findings.EnumerateArray(),
                finding => finding.GetProperty("ruleKey").GetString() == "spa.hash-route");

            var requests = await _fixture.Fixture.RequestsAsync();
            Assert.Equal(0, requests.GetProperty("nonGet").GetArrayLength());
        }
        finally
        {
            await CleanupAsync(projectId, configurationId, auditId);
        }
    }

    /// <summary>hashRouteMode absent (default off): fragments discarded, no '#' rows.</summary>
    [Fact]
    public async Task HashRouteModeAbsent_DiscardsFragments_DefaultOff()
    {
        var projectId = await CreateProjectAsync("WP-11-05 hash-route default");
        long configurationId = 0;
        long auditId = 0;
        try
        {
            configurationId = await CreateJsConfigurationAsync(projectId, "hash-route-default",
                [FixtureSite.BaseUrl + "/hash-app/"], hashRouteMode: null);

            auditId = await StartAuditAsync(configurationId, maxUrls: 15, maxDepth: 2);
            await _fixture.WaitForTerminalAsync(auditId, TimeSpan.FromSeconds(180));

            var urls = await Rest.GetDataAsync(_fixture.Http, $"/api/audits/{auditId}/urls?limit=500");
            Assert.DoesNotContain(urls.EnumerateArray(),
                row => (row.GetProperty("canonicalUrl").GetString() ?? "").Contains('#', StringComparison.Ordinal));
        }
        finally
        {
            await CleanupAsync(projectId, configurationId, auditId);
        }
    }

    private async Task<long> CreateProjectAsync(string name)
    {
        var create = await Rest.SendAsync(_fixture.Http, "POST", "/api/projects", new { name });
        Assert.Equal(201, create.Status);
        return long.Parse(create.Root.GetProperty("data").GetProperty("id").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
    }

    private async Task<long> CreateJsConfigurationAsync(long projectId, string name, string[] startUrls, bool? hashRouteMode)
    {
        // A null hashRouteMode omits the carrier (absent → default off, §7.19).
        var body = hashRouteMode is { } mode
            ? new
            {
                name,
                startUrls,
                captureMode = "js",
                hashRouteMode = mode,
                rendering = new { enabled = true, infiniteScroll = false, captureConsole = false },
                limits = new { maxUrls = 15, maxDepth = 2, maxDurationSeconds = 120 },
            }
            : (object)new
            {
                name,
                startUrls,
                captureMode = "js",
                rendering = new { enabled = true, infiniteScroll = false, captureConsole = false },
                limits = new { maxUrls = 15, maxDepth = 2, maxDurationSeconds = 120 },
            };

        var create = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", body);
        Assert.Equal(201, create.Status);
        return long.Parse(create.Root.GetProperty("data").GetProperty("id").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
    }

    private async Task<long> StartAuditAsync(long configurationId, int maxUrls, int maxDepth)
    {
        var start = await Rest.PostDataAsync(_fixture.Http, "/api/audits", new
        {
            configurationId = configurationId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            limitOverrides = new { maxUrls, maxDepth, maxDurationSeconds = 120 },
        });
        return long.Parse(start.GetProperty("auditId").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
    }

    private async Task CleanupAsync(long projectId, long configurationId, long auditId)
    {
        if (auditId != 0)
        {
            await Rest.SendAsync(_fixture.Http, "POST", $"/api/audits/{auditId}/cancel", new { });
        }

        if (configurationId != 0)
        {
            await Rest.SendAsync(_fixture.Http, "DELETE", $"/api/configurations/{configurationId}");
        }

        await Rest.SendAsync(_fixture.Http, "DELETE", $"/api/projects/{projectId}");
    }
}