using System.Data.Common;
using System.Net;
using CrawlForge.Api.Controllers;
using CrawlForge.Contracts.Api;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Intelligence;
using CrawlForge.Contracts.Persistence;
using CrawlForge.Data.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CrawlForge.Api.Tests.Controllers;

/// <summary>
/// Route-by-route contract tests for the MarTech analytics explorer/coverage
/// and the GEO llms.txt validation / bot-governance matrix.
/// </summary>
public sealed class AnalyticsGeoRouteTests
{
    private static async Task<(long AuditId, UrlRecordDto Url)> SeedAuditWithUrlAsync(ControllerTestHost host)
    {
        var (project, configuration) = await host.SeedProjectAsync();
        var audit = await host.SeedAuditAsync(project.Id, configuration.Id);
        var url = await host.SeedUrlAsync(audit.Id, "https://example.com/page");
        return (audit.Id, url);
    }

    [Fact]
    public async Task Analytics_ReturnsTagsConsentAndFindings()
    {
        await using var host = await ControllerTestHost.CreateAsync();
        var (auditId, url) = await SeedAuditWithUrlAsync(host);
        var writes = host.Get<IWriteRepository<AnalyticsDetectionDto>>();
        await writes.CreateAsync(new AnalyticsDetectionDto(0, auditId, url.Id, "Google Analytics", "GTM-1", "dom", null));
        await writes.CreateAsync(new AnalyticsDetectionDto(0, auditId, url.Id, "ConsentMode", null, "dom", "consent-mode-v2"));
        await writes.CreateAsync(new AnalyticsDetectionDto(0, auditId, url.Id, "Beacon", null, "proxy", null));
        await host.SeedFindingAsync(auditId, "analytics.missing-consent", AuditCategory.AnalyticsTagging);

        var response = await host.Client.GetAsync($"/api/audits/{auditId}/analytics");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.ReadDataAsync<AnalyticsResponseWire>();
        Assert.Equal(3, result.Tags.Count);
        Assert.Contains(result.Tags, t => t.Name == "Google Analytics" && t.ContainerId == "GTM-1");
        Assert.True(result.Consent.ConsentModeV2Present);
        Assert.True(result.Consent.BeaconPresent);
        Assert.Equal(1, result.Consent.PagesWithConsent);
        Assert.Single(result.Findings);
    }

    [Fact]
    public async Task Analytics_ProjectsStoredDataLayerForOwnedUrlOnly()
    {
        await using var host = await ControllerTestHost.CreateAsync();
        var (auditId, url) = await SeedAuditWithUrlAsync(host);
        var (otherAuditId, _) = await SeedAuditWithUrlAsync(host);
        await host.Get<IWriteRepository<UrlElementDto>>().CreateAsync(new UrlElementDto(
            0, url.Id, ElementGroups.DataLayerSnapshot,
            """{"pushCount":1,"inspection":{"source":"rendered","truncated":false,"events":[{"sequence":0,"event":"page_view","excerpt":"bounded","wellFormed":true}]}}""", 0));

        var response = await host.Client.GetAsync($"/api/audits/{auditId}/analytics?urlId={url.Id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var report = await response.ReadDataAsync<AnalyticsResponseWire>();
        var dataLayer = Assert.IsType<AnalyticsDataLayerWire>(report.DataLayer);
        Assert.Equal(url.Id.ToString(), dataLayer.UrlId);
        Assert.Equal(url.CanonicalUrl, dataLayer.Url);
        Assert.Equal("rendered", dataLayer.Source);
        Assert.Equal("page_view", Assert.Single(dataLayer.Events).Event);

        var foreign = await host.Client.GetAsync($"/api/audits/{otherAuditId}/analytics?urlId={url.Id}");
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
    }

    [Fact]
    public async Task Analytics_ProjectsRuntimeArtifactInPreferenceToScriptInspection()
    {
        await using var host = await ControllerTestHost.CreateAsync();
        var (auditId, url) = await SeedAuditWithUrlAsync(host);
        await host.Get<IWriteRepository<UrlElementDto>>().CreateAsync(new UrlElementDto(
            0, url.Id, ElementGroups.DataLayerSnapshot,
            """{"inspection":{"source":"rendered","events":[{"sequence":0,"event":"not_executed","excerpt":"","wellFormed":true}]}}""", 0));
        using var payload = new MemoryStream("""{"truncated":true,"events":[{"sequence":2,"name":"actual_event"}]}"""u8.ToArray());
        var artifact = await host.Get<IContentStore>().PutAsync(auditId, url.Id, ContentArtifactKind.RenderedDataLayer, payload);
        // The controller test double stores bytes but does not write the index.
        await host.Get<IWriteRepository<ContentArtifactDto>>().CreateAsync(artifact with { Id = 0 });

        var response = await host.Client.GetAsync($"/api/audits/{auditId}/analytics?urlId={url.Id}");
        var dataLayer = Assert.IsType<AnalyticsDataLayerWire>((await response.ReadDataAsync<AnalyticsResponseWire>()).DataLayer);
        Assert.Equal("runtime", dataLayer.Source);
        Assert.True(dataLayer.Truncated);
        Assert.Equal("actual_event", Assert.Single(dataLayer.Events).Event);
    }

    [Fact]
    public async Task Analytics_Coverage_ComputesPerContainerRatio()
    {
        await using var host = await ControllerTestHost.CreateAsync();
        var (auditId, url) = await SeedAuditWithUrlAsync(host);
        await host.SeedUrlAsync(auditId, "https://example.com/other");
        await host.Get<IWriteRepository<AnalyticsDetectionDto>>().CreateAsync(
            new AnalyticsDetectionDto(0, auditId, url.Id, "Google Analytics", "GTM-1", "dom", null));

        var response = await host.Client.GetAsync($"/api/audits/{auditId}/analytics/coverage");
        using var document = await response.ReadJsonAsync();
        ControllerTestHelpers.AssertPagination(document.RootElement, 0, 50, 1);
        var items = await response.ReadDataAsync<List<ContainerCoverageWire>>();
        var row = Assert.Single(items);
        Assert.Equal("GTM-1", row.ContainerId);
        Assert.Equal(2, row.IndexablePages);
        Assert.Equal(1, row.PagesWithContainer);
        Assert.Equal(0.5, row.Coverage);
    }

    [Fact]
    public async Task Analytics_Coverage_CountsOnlyIndexablePages()
    {
        await using var host = await ControllerTestHost.CreateAsync();
        var (auditId, indexable) = await SeedAuditWithUrlAsync(host);
        var noindex = await host.Get<IWriteRepository<UrlRecordDto>>().CreateAsync(new UrlRecordDto(
            0, auditId, "https://example.com/noindex", "example.com", "/noindex", 0,
            DiscoverySource.Seed, CrawlStatusClass.Success, 200, null, "text/html", 1000, null,
            RobotsState.Allowed, IndexabilityFlags.Noindex, IsIndexable: false));
        var detections = host.Get<IWriteRepository<AnalyticsDetectionDto>>();
        await detections.CreateAsync(new AnalyticsDetectionDto(0, auditId, indexable.Id, "Google Analytics", "GTM-1", "dom", null));
        await detections.CreateAsync(new AnalyticsDetectionDto(0, auditId, noindex.Id, "Google Analytics", "GTM-1", "dom", null));
        await detections.CreateAsync(new AnalyticsDetectionDto(0, auditId, noindex.Id, "LinkedIn Insight", "GTM-NOINDEX", "dom", null));

        var response = await host.Client.GetAsync($"/api/audits/{auditId}/analytics/coverage");
        var items = await response.ReadDataAsync<List<ContainerCoverageWire>>();

        // The same container on one indexable and one noindex page counts the indexable page only.
        var shared = items.Single(row => row.ContainerId == "GTM-1");
        Assert.Equal(1, shared.IndexablePages);
        Assert.Equal(1, shared.PagesWithContainer);
        Assert.Equal(1.0, shared.Coverage);

        // A container seen only on the noindex page keeps its row at zero indexable coverage.
        var noindexOnly = items.Single(row => row.ContainerId == "GTM-NOINDEX");
        Assert.Equal(1, noindexOnly.IndexablePages);
        Assert.Equal(0, noindexOnly.PagesWithContainer);
        Assert.Equal(0.0, noindexOnly.Coverage);
    }

    [Fact]
    public async Task Analytics_Coverage_ReadsPastTheTenThousandRowCap()
    {
        await using var host = await ControllerTestHost.CreateAsync();
        var (project, configuration) = await host.SeedProjectAsync();
        var audit = await host.SeedAuditAsync(project.Id, configuration.Id);
        const int urlCount = 10_001;
        var ids = await SeedUrlsAsync(host, audit.Id, urlCount);
        var detections = host.Get<IWriteRepository<AnalyticsDetectionDto>>();
        await detections.CreateAsync(new AnalyticsDetectionDto(0, audit.Id, ids[0], "Google Analytics", "GTM-BIG", "dom", null));
        await detections.CreateAsync(new AnalyticsDetectionDto(0, audit.Id, ids[^1], "Google Analytics", "GTM-BIG", "dom", null));

        var response = await host.Client.GetAsync($"/api/audits/{audit.Id}/analytics/coverage");
        var items = await response.ReadDataAsync<List<ContainerCoverageWire>>();

        // Both the denominator and the numerator page past the repository's 10,000-row window.
        var row = Assert.Single(items);
        Assert.Equal("GTM-BIG", row.ContainerId);
        Assert.Equal(urlCount, row.IndexablePages);
        Assert.Equal(2, row.PagesWithContainer);
        Assert.Equal(2.0 / urlCount, row.Coverage, 10);
    }

    [Fact]
    public async Task Analytics_Coverage_WireShapeIsUnchanged()
    {
        await using var host = await ControllerTestHost.CreateAsync();
        var (auditId, url) = await SeedAuditWithUrlAsync(host);
        await host.Get<IWriteRepository<AnalyticsDetectionDto>>().CreateAsync(
            new AnalyticsDetectionDto(0, auditId, url.Id, "Google Analytics", "GTM-1", "dom", null));

        var response = await host.Client.GetAsync($"/api/audits/{auditId}/analytics/coverage");
        using var document = await response.ReadJsonAsync();
        var row = document.RootElement.GetProperty("data").EnumerateArray().Single();
        Assert.Equal(
            ["containerId", "containerName", "indexablePages", "pagesWithContainer", "coverage"],
            row.EnumerateObject().Select(property => property.Name));
    }

    /// <summary>Seeds <paramref name="count"/> indexable URL rows in one transaction.</summary>
    private static async Task<List<long>> SeedUrlsAsync(ControllerTestHost host, long auditId, int count)
    {
        var map = EntityMap<UrlRecordDto>.Instance.Map;
        var ids = new List<long>(count);
        await using var connection = await host.Provider.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        for (var index = 0; index < count; index++)
        {
            var record = new UrlRecordDto(
                0, auditId, $"https://example.com/page/{index}", "example.com", $"/page/{index}", 0,
                DiscoverySource.Seed, CrawlStatusClass.Success, 200, null, "text/html", 1000, null,
                RobotsState.Allowed, IndexabilityFlags.None, IsIndexable: true);
            var created = (UrlRecordDto)await RepositoryOps.CreateAsync(
                map, host.Provider.Kind, record, connection, transaction);
            ids.Add(created.Id);
        }
        await transaction.CommitAsync();
        return ids;
    }

    [Fact]
    public async Task Analytics_InvalidView_ReturnsValidation()
    {
        await using var host = await ControllerTestHost.CreateAsync();
        var (auditId, _) = await SeedAuditWithUrlAsync(host);
        var response = await host.Client.GetAsync($"/api/audits/{auditId}/analytics?view=bogus");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await ControllerTestHelpers.AssertErrorShape(response, "validation");
    }

    [Fact]
    public async Task Geo_LlmsTxt_ProjectsHostValidation()
    {
        await using var host = await ControllerTestHost.CreateAsync();
        var (auditId, _) = await SeedAuditWithUrlAsync(host);
        host.Fakes.Geo.Result = new GeoReadinessResult(
            75,
            [new LlmsTxtValidation("example.com", true, false, ["https://example.com/broken"], ["Missing H1"])],
            []);

        var response = await host.Client.GetAsync($"/api/audits/{auditId}/geo/llms-txt");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var items = await response.ReadDataAsync<List<LlmsTxtValidationWire>>();
        var row = Assert.Single(items);
        Assert.Equal("example.com", row.Host);
        Assert.Equal("https://example.com/llms.txt", row.Url);
        Assert.True(row.Present);
        Assert.False(row.Valid);
        Assert.Contains("Missing H1", row.Issues);
        Assert.Contains(row.Issues, i => i.Contains("broken"));
    }

    [Fact]
    public async Task Geo_Governance_ProjectsRows_WithEvidenceAndFilter()
    {
        await using var host = await ControllerTestHost.CreateAsync();
        var (auditId, _) = await SeedAuditWithUrlAsync(host);
        host.Fakes.Governance.Rows =
        [
            new GovernanceMatrixRowDto(0, auditId, "GPTBot", "/", AiAgentPurpose.Search, GovernanceVerdict.Allow,
                "{\"host\":\"example.com\",\"matchedRule\":{\"allow\":true,\"path\":\"/\"},\"directives\":[\"user-agent\",\"allow\"]}"),
            new GovernanceMatrixRowDto(0, auditId, "CCBot", "/", AiAgentPurpose.Training, GovernanceVerdict.Deny,
                "{\"host\":\"example.com\",\"matchedRule\":{\"allow\":false,\"path\":\"/\"}}"),
        ];

        var response = await host.Client.GetAsync($"/api/audits/{auditId}/geo/governance");
        using var document = await response.ReadJsonAsync();
        ControllerTestHelpers.AssertPagination(document.RootElement, 0, 50, 2);
        var items = await response.ReadDataAsync<List<BotGovernanceRowWire>>();
        var gpt = items.Single(r => r.BotName == "GPTBot");
        Assert.True(gpt.Allowed);
        Assert.True(gpt.RobotsTxtAllowed);
        Assert.Equal("example.com", gpt.Host);
        Assert.Null(gpt.LlmsTxtAllowed);
        Assert.Contains("user-agent", gpt.Notes!);
        var cc = items.Single(r => r.BotName == "CCBot");
        Assert.False(cc.Allowed);
        Assert.False(cc.RobotsTxtAllowed);

        var filtered = await (await host.Client.GetAsync($"/api/audits/{auditId}/geo/governance?botName=ccbot")).ReadDataAsync<List<BotGovernanceRowWire>>();
        Assert.Single(filtered);
    }

    [Fact]
    public async Task Geo_UnknownAudit_ReturnsNotFound()
    {
        await using var host = await ControllerTestHost.CreateAsync();
        var response = await host.Client.GetAsync("/api/audits/999/geo/governance");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
