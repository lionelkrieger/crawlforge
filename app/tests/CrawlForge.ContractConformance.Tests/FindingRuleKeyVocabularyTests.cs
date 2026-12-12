using System.Text.Json;
using CrawlForge.ContractConformance.Tests.Harness;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Data.Repositories;
using CrawlForge.Data.Sqlite;
using Xunit;

namespace CrawlForge.ContractConformance.Tests;

/// <summary>
/// WP-12-A1 (D-041/CR-032) finding rule-key vocabulary conformance. The
/// producer is the real storage write (repository → the EXISTING findings
/// table, no schema change); the consumer is the REAL findings route
/// (GET /api/audits/{id}/findings → AuditWireMapper.ToFinding → FindingWire).
/// The additive <c>indexability.robots-unreachable</c> key survives verbatim,
/// keeps the indexability category, and its evidence (status/error + time)
/// reaches the wire.
/// </summary>
[Collection(LiveBackendCollection.Name)]
public sealed class FindingRuleKeyVocabularyTests
{
    private const string EvidenceJson =
        """{"message":"robots.txt unreachable (503)","host":"127.0.0.1:47312","statusCode":503,"observedAt":"2026-12-12T10:00:00Z"}""";

    private readonly LiveBackendFixture _fixture;

    /// <summary>Creates the suite over the shared live backend.</summary>
    /// <param name="fixture">Shared live-backend fixture.</param>
    public FindingRuleKeyVocabularyTests(LiveBackendFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task RobotsUnreachableFinding_ReachesTheRealFindingsRoute()
    {
        using var provider = new SqliteDbProvider(new SqliteProviderOptions { DatabasePath = _fixture.DbPath });
        var audits = new SqlRepository<AuditDto>(provider);
        var findings = new SqlRepository<FindingDto>(provider);
        var audit = await audits.CreateAsync(new AuditDto(
            Id: 0,
            ProjectId: _fixture.ProjectId,
            ConfigurationId: _fixture.ConfigurationId,
            ConfigurationSnapshotJson: "{}",
            Status: AuditStatus.Completed,
            Phase: AuditPhase.Finished,
            StartedAt: DateTimeOffset.UtcNow,
            FinishedAt: DateTimeOffset.UtcNow,
            CountersJson: "{}",
            EngineVersion: "conformance-rule-key",
            IsDeleted: false));
        try
        {
            await findings.CreateAsync(new FindingDto(
                Id: 0,
                AuditId: audit.Id,
                RuleKey: FindingRuleKeys.IndexabilityRobotsUnreachable,
                Category: AuditCategory.Indexability,
                Severity: FindingSeverity.Error,
                UrlId: null,
                EvidenceJson: EvidenceJson,
                RecommendationKey: null,
                IsSuppressed: false));

            var wire = await Rest.GetDataAsync(_fixture.Http, $"/api/audits/{audit.Id}/findings?limit=100");
            var row = Assert.Single(wire.EnumerateArray());

            // The additive key is carried verbatim; the category stays indexability.
            Assert.Equal(FindingRuleKeys.IndexabilityRobotsUnreachable, row.GetProperty("ruleKey").GetString());
            Assert.Equal("indexability", row.GetProperty("category").GetString());
            Assert.Equal("error", row.GetProperty("severity").GetString());
            Assert.Equal("robots.txt unreachable (503)", row.GetProperty("message").GetString());

            // Evidence (status/error + time) is projected additively.
            var evidence = row.GetProperty("evidence");
            Assert.Equal(JsonValueKind.Object, evidence.ValueKind);
            var details = evidence.GetProperty("details");
            Assert.Equal(503, details.GetProperty("statusCode").GetInt32());
            Assert.Equal("127.0.0.1:47312", details.GetProperty("host").GetString());
            Assert.Equal("2026-12-12T10:00:00Z", details.GetProperty("observedAt").GetString());
        }
        finally
        {
            await audits.DeleteAsync(audit.Id);
        }
    }
}
