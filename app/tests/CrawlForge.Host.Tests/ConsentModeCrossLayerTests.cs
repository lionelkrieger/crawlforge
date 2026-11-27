using System.Text.Json;
using CrawlForge.Api.Controllers;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;
using CrawlForge.Crawler.Rendering;
using CrawlForge.Data.ContentStore;
using CrawlForge.Host;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CrawlForge.Host.Tests;

/// <summary>
/// D1/D-026 (WP-10-04 finish) cross-layer consent proof. The producer is the
/// REAL rendered-waterfall writer (<see cref="NetworkWaterfallArtifactWriter"/>,
/// CR-006 CDP-direct capture) persisted through the real content store; the
/// consumer is the REAL analysis path — BuildStoredContextAsync maps the stored
/// waterfall onto PageAuditContext.CapturedRequests, the registered
/// ConsentModeAnalyzer sequences the hit against consent, and the engine emits
/// the finding through the shared emitter. An offline re-audit over the stored
/// dataset must raise analytics.consent-mode-missing for a tag fired without a
/// default consent declaration. Both the vendor-marked hit and a configured
/// custom first-party beacon are proven (the latter is the fixture /collect
/// shape the live js consent proof uses).
/// </summary>
public sealed class ConsentModeCrossLayerTests : IDisposable
{
    private static readonly JsonSerializerOptions SnapshotJson = ApiJsonOptions.Create();
    private static readonly DateTimeOffset HitTime = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

    private readonly string _dataDirectory =
        Path.Combine(Path.GetTempPath(), "crawlforge-consent-xlayer", Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task VendorMarkedHit_BeforeConsent_RaisesConsentModeMissing_ThroughRealAnalysis()
    {
        await AssertConsentFindingAsync(
            hitUrl: "https://www.google-analytics.com/g/collect?v=2&tid=G-TEST&en=page_view",
            beaconPatternsJson: null);
    }

    [Fact]
    public async Task ConfiguredCustomBeaconHit_BeforeConsent_RaisesConsentModeMissing_ThroughRealAnalysis()
    {
        // The fixture first-party beacon: a same-origin /collect hit that the
        // vendor marker list does NOT classify; the configured network pattern
        // (D-026 custom-beacon support) makes it count as an analytics hit.
        string beaconPatternsJson = JsonSerializer.Serialize(new[]
        {
            new { name = "fixture-tag", pattern = "/collect\\?ev=page_view", target = "network" },
        }, SnapshotJson);

        await AssertConsentFindingAsync(
            hitUrl: "https://fixture.test/collect?ev=page_view&consent=none",
            beaconPatternsJson: beaconPatternsJson);
    }

    // ------------------------------------------------------------------
    // Core proof
    // ------------------------------------------------------------------

    private async Task AssertConsentFindingAsync(string hitUrl, string? beaconPatternsJson)
    {
        await using var backend = await CrawlForgeBackend.StartAsync(
            [$"--CrawlForge:DataDirectory={_dataDirectory}", "--CrawlForge:Port=0"]);

        var projects = backend.App.Services.GetRequiredService<IWriteRepository<ProjectDto>>();
        var project = await projects.CreateAsync(new ProjectDto(
            0, "Consent Cross-Layer", null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, false));

        var configurations = backend.App.Services.GetRequiredService<IWriteRepository<CrawlConfigurationDto>>();
        var configuration = await configurations.CreateAsync(new CrawlConfigurationDto(
            0, project.Id, "default", JsonSerializer.Serialize(new[] { "https://fixture.test/consent.html" }),
            null, null, null, RenderMode.Always, null, null, null, null, null,
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow)
        {
            ConsentModeEnabled = true,
            BeaconPatternsJson = beaconPatternsJson,
        });

        // A completed source audit whose frozen snapshot carries the config.
        var audits = backend.App.Services.GetRequiredService<IWriteRepository<AuditDto>>();
        var source = await audits.CreateAsync(new AuditDto(
            0, project.Id, configuration.Id,
            JsonSerializer.Serialize(configuration, SnapshotJson),
            AuditStatus.Completed, AuditPhase.Finished,
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, "{}", "tests", false));

        var urls = backend.App.Services.GetRequiredService<IWriteRepository<UrlRecordDto>>();
        var url = await urls.CreateAsync(new UrlRecordDto(
            0, source.Id, "https://fixture.test/consent.html", "fixture.test", "/consent.html", 0,
            DiscoverySource.Seed, CrawlStatusClass.Success, 200, null, "text/html", 512,
            null, RobotsState.Allowed, IndexabilityFlags.None, true));

        // Producer side: real content store + real waterfall writer.
        var store = backend.App.Services.GetRequiredService<IContentStore>();
        const string html = "<!doctype html><html><head><title>Consent</title></head>" +
            "<body><p>Tag fires without a default consent declaration.</p></body></html>";
        await PutArtifactAsync(store, source.Id, url.Id, ContentArtifactKind.Body, html);
        await PutArtifactAsync(store, source.Id, url.Id, ContentArtifactKind.RenderedDom, html);

        double requestTimeSeconds = HitTime.ToUnixTimeMilliseconds() / 1000.0;
        var entries = new[]
        {
            new RenderedNetworkEntry(
                hitUrl, "xhr", "GET", 200, "application/json",
                TransferredBytes: 128, EncodedDataLength: 120,
                TimingJson: $"{{\"requestTime\":{requestTimeSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)},\"receiveHeadersEnd\":5}}"),
        };
        await NetworkWaterfallArtifactWriter.PersistAsync(store, source.Id, url.Id, entries);

        // Consumer side: offline re-audit over the stored dataset.
        var reAuditPort = backend.App.Services.GetRequiredService<IReAuditExecutionPort>();
        var reAuditId = await reAuditPort.ReAuditAsync(source.Id, refresh: false);
        var reAudit = await WaitForStatusAsync(backend, reAuditId, AuditStatus.Completed, TimeSpan.FromSeconds(60));
        Assert.Equal(AuditStatus.Completed, reAudit.Status);

        var findings = backend.App.Services.GetRequiredService<IReadRepository<FindingDto>>();
        var page = await findings.ListAsync(new ListQuery(0, 500,
            new Dictionary<string, string> { ["auditId"] = reAuditId.ToString() }));
        Assert.Contains(page.Items, f => f.RuleKey == FindingRuleKeys.AnalyticsConsentModeMissing);

        // Consent state routed through the locked consent-compliance metric (0 = violating).
        var metrics = backend.App.Services.GetRequiredService<IReadRepository<MetricSummaryDto>>();
        var metricPage = await metrics.ListAsync(new ListQuery(0, 500,
            new Dictionary<string, string> { ["auditId"] = reAuditId.ToString() }));
        Assert.Contains(metricPage.Items, m => m.MetricKey == MetricKeys.ConsentCompliance && m.Value == 0);
    }

    private static async Task PutArtifactAsync(IContentStore store, long auditId, long urlId, ContentArtifactKind kind, string html)
    {
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(html));
        await store.PutAsync(auditId, urlId, kind, stream);
    }

    private static async Task<AuditDto> WaitForStatusAsync(
        CrawlForgeBackend backend, long auditId, AuditStatus status, TimeSpan timeout)
    {
        var reads = backend.App.Services.GetRequiredService<IReadRepository<AuditDto>>();
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            var audit = await reads.GetByIdAsync(auditId);
            if (audit is not null && audit.Status == status)
            {
                return audit;
            }

            if (audit?.Status == AuditStatus.Failed)
            {
                throw new InvalidOperationException($"Audit {auditId} failed: {audit.CountersJson}");
            }

            await Task.Delay(100);
        }

        throw new TimeoutException($"Audit {auditId} did not reach {status} within {timeout}.");
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_dataDirectory))
            {
                Directory.Delete(_dataDirectory, recursive: true);
            }
        }
        catch (IOException)
        {
            // Best-effort cleanup of the per-test temp directory.
        }
    }
}