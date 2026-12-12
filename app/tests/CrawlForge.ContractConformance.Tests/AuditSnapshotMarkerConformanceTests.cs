using System.Text.Json;
using CrawlForge.ContractConformance.Tests.Harness;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Data.Repositories;
using CrawlForge.Data.Sqlite;
using Xunit;

namespace CrawlForge.ContractConformance.Tests;

/// <summary>
/// WP-12-A1 (D-041/CR-032) audit-snapshot marker conformance. The producer is
/// the real storage write (repository → the EXISTING
/// audits.configuration_snapshot_json column, no schema migration); the
/// consumer is the REAL audit detail route (GET /api/audits/{id} →
/// AuditWireMapper.ToDetail → wire). The additive runWithoutRobotsRules marker
/// projects true/false when present and null when absent, so a baseline audit
/// stays unchanged on the wire.
/// </summary>
[Collection(LiveBackendCollection.Name)]
public sealed class AuditSnapshotMarkerConformanceTests
{
    private readonly LiveBackendFixture _fixture;

    /// <summary>Creates the suite over the shared live backend.</summary>
    /// <param name="fixture">Shared live-backend fixture.</param>
    public AuditSnapshotMarkerConformanceTests(LiveBackendFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task RunWithoutRobotsRulesMarker_ProjectsThroughTheRealDetailRoute()
    {
        var auditId = await CreateAuditWithSnapshotAsync($"{{\"{AuditSnapshotDocument.RunWithoutRobotsRules}\":true}}");
        try
        {
            var detail = await Rest.GetDataAsync(_fixture.Http, $"/api/audits/{auditId}");
            Assert.True(detail.GetProperty("runWithoutRobotsRules").GetBoolean());
        }
        finally
        {
            await DeleteAuditAsync(auditId);
        }
    }

    [Fact]
    public async Task ExplicitFalseMarker_ProjectsFalse()
    {
        var auditId = await CreateAuditWithSnapshotAsync($"{{\"{AuditSnapshotDocument.RunWithoutRobotsRules}\":false}}");
        try
        {
            var detail = await Rest.GetDataAsync(_fixture.Http, $"/api/audits/{auditId}");
            Assert.False(detail.GetProperty("runWithoutRobotsRules").GetBoolean());
        }
        finally
        {
            await DeleteAuditAsync(auditId);
        }
    }

    [Fact]
    public async Task AbsentMarker_ProjectsNull_ForTheBaselineFixtureAudit()
    {
        // The shared fixture audit ran with robots rules available: no marker is
        // written, so the additive member stays null on the wire.
        var detail = await Rest.GetDataAsync(_fixture.Http, $"/api/audits/{_fixture.AuditId}");
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("runWithoutRobotsRules").ValueKind);
    }

    /// <summary>Creates a dedicated synthetic audit row (real repository write) with the given snapshot.</summary>
    private async Task<long> CreateAuditWithSnapshotAsync(string snapshotJson)
    {
        using var provider = new SqliteDbProvider(new SqliteProviderOptions { DatabasePath = _fixture.DbPath });
        var audits = new SqlRepository<AuditDto>(provider);
        var created = await audits.CreateAsync(new AuditDto(
            Id: 0,
            ProjectId: _fixture.ProjectId,
            ConfigurationId: _fixture.ConfigurationId,
            ConfigurationSnapshotJson: snapshotJson,
            Status: AuditStatus.Completed,
            Phase: AuditPhase.Finished,
            StartedAt: DateTimeOffset.UtcNow,
            FinishedAt: DateTimeOffset.UtcNow,
            CountersJson: "{}",
            EngineVersion: "conformance-snapshot-marker",
            IsDeleted: false));
        return created.Id;
    }

    private async Task DeleteAuditAsync(long auditId)
    {
        using var provider = new SqliteDbProvider(new SqliteProviderOptions { DatabasePath = _fixture.DbPath });
        var audits = new SqlRepository<AuditDto>(provider);
        await audits.DeleteAsync(auditId);
    }
}
