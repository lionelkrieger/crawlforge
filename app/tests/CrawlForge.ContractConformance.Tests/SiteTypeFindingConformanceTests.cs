using System.Text.Json;
using CrawlForge.ContractConformance.Tests.Harness;
using Xunit;

namespace CrawlForge.ContractConformance.Tests;

/// <summary>
/// WP-11-05 F (D-033): site-type finding producer→consumer conformance through
/// REAL REST, no mocks. A real js-mode fixture audit runs the always-on read-only
/// <c>SiteTypeRuleAnalyzer</c> (registered in the AuditRuleHost by WP-11-05 A and
/// dispatched through the real analysis pipeline); the findings are read back
/// through the real GET findings route and asserted for rule key + FindingWire
/// shape. The client-side redirect target URL row produced by WP-11-05 E is
/// asserted through the real GET urls route, and the fixture recorder proves the
/// crawl stayed GET-only (no destructive control triggered).
/// </summary>
[Collection(LiveBackendCollection.Name)]
public sealed class SiteTypeFindingConformanceTests
{
    private static readonly string[] SiteTypeRuleKeys =
    [
        "spa.hash-route",
        "redirect.client-side",
        "navigation.postback",
        "performance.viewstate-weight",
    ];

    private readonly LiveBackendFixture _fixture;

    /// <summary>Creates the suite over the shared live backend.</summary>
    /// <param name="fixture">Shared live-backend fixture.</param>
    public SiteTypeFindingConformanceTests(LiveBackendFixture fixture) => _fixture = fixture;

    /// <summary>
    /// The four site-type trap pages, rendered in js mode, produce their findings
    /// through the real engine and the findings reach the real REST consumer.
    /// </summary>
    [Fact]
    public async Task JsFixtureAudit_SiteTypeFindings_ReachRealRestConsumer()
    {
        var projectId = await CreateProjectAsync("WP-11-05 site-type findings");
        long configurationId = 0;
        long auditId = 0;
        try
        {
            configurationId = await CreateJsConfigurationAsync(projectId, "site-type-findings",
            [
                FixtureSite.BaseUrl + "/pages/js-redirect.html",
                FixtureSite.BaseUrl + "/pages/postback.aspx",
                FixtureSite.BaseUrl + "/pages/viewstate-large.aspx",
                FixtureSite.BaseUrl + "/hash-app/",
            ], hashRouteMode: true);

            auditId = await StartAuditAsync(configurationId, maxUrls: 25, maxDepth: 2);
            await _fixture.WaitForTerminalAsync(auditId, TimeSpan.FromSeconds(240));

            var findings = await Rest.GetDataAsync(_fixture.Http, $"/api/audits/{auditId}/findings?limit=1000");
            Assert.Equal(JsonValueKind.Array, findings.ValueKind);
            var ruleKeys = findings.EnumerateArray()
                .Select(f => f.GetProperty("ruleKey").GetString())
                .ToHashSet(StringComparer.Ordinal);

            // Producer→consumer: every site-type trap finding is present on the wire.
            Assert.Contains("redirect.client-side", ruleKeys);
            Assert.Contains("navigation.postback", ruleKeys);
            Assert.Contains("performance.viewstate-weight", ruleKeys);
            Assert.Contains("spa.hash-route", ruleKeys);

            // FindingWire shape for the site-type findings (lowercase severity, etc.).
            foreach (var finding in findings.EnumerateArray())
            {
                var key = finding.GetProperty("ruleKey").GetString()!;
                if (!SiteTypeRuleKeys.Contains(key, StringComparer.Ordinal))
                {
                    continue;
                }

                Assert.Equal(JsonValueKind.String, finding.GetProperty("id").ValueKind);
                Assert.Equal(JsonValueKind.String, finding.GetProperty("severity").ValueKind);
                Assert.Equal(JsonValueKind.String, finding.GetProperty("category").ValueKind);
                Assert.Equal(JsonValueKind.String, finding.GetProperty("message").ValueKind);
                var severity = finding.GetProperty("severity").GetString()!;
                Assert.Equal(severity, severity.ToLowerInvariant());
                if (finding.TryGetProperty("evidence", out var evidence) && evidence.ValueKind != JsonValueKind.Null)
                {
                    Assert.Equal(JsonValueKind.Object, evidence.ValueKind);
                }
            }

            // WP-11-05 E: the client-side redirect target URL row exists on the wire.
            var urls = await Rest.GetDataAsync(_fixture.Http, $"/api/audits/{auditId}/urls?limit=500");
            Assert.Contains(urls.EnumerateArray(),
                row => (row.GetProperty("canonicalUrl").GetString() ?? "")
                    .EndsWith("/pages/js-redirect-target.html", StringComparison.Ordinal));

            // Safety: the crawl stayed GET-only (click discovery is off here; the
            // site-type rules are read-only). No destructive control was triggered.
            var requests = await _fixture.Fixture.RequestsAsync();
            Assert.Equal(0, requests.GetProperty("nonGet").GetArrayLength());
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

    private async Task<long> CreateJsConfigurationAsync(long projectId, string name, string[] startUrls, bool hashRouteMode)
    {
        var create = await Rest.SendAsync(_fixture.Http, "POST", $"/api/projects/{projectId}/configurations", new
        {
            name,
            startUrls,
            captureMode = "js",
            hashRouteMode,
            rendering = new { enabled = true, infiniteScroll = false, captureConsole = false },
            limits = new { maxUrls = 25, maxDepth = 2, maxDurationSeconds = 120 },
        });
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