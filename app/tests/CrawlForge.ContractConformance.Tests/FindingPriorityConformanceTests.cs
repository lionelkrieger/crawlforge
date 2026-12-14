using System.Text.Json;
using CrawlForge.Audit.Pipeline;
using CrawlForge.ContractConformance.Tests.Harness;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Data.Repositories;
using CrawlForge.Data.Sqlite;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CrawlForge.ContractConformance.Tests;

/// <summary>
/// WP-12-A3 (D-052, CR-020/D-019) finding-model conformance. The producer is
/// the REAL <see cref="FindingEmitter"/> over the REAL rule catalog; the middle
/// is the REAL persistence path (SqlRepository → findings.business_importance /
/// remediation_effort, schema v9); the consumers are the REAL findings REST
/// route (GET /api/audits/{id}/findings → AuditWireMapper.ToFinding) and the
/// REAL MCP high-severity-findings resource. Baseline findings keep every
/// existing member and carry no typed priority; the fixture database proves the
/// fresh-migration shape (nullable columns, ledger version 9).
/// </summary>
[Collection(LiveBackendCollection.Name)]
public sealed class FindingPriorityConformanceTests
{
    private readonly LiveBackendFixture _fixture;

    /// <summary>Creates the suite over the shared live backend.</summary>
    /// <param name="fixture">Shared live-backend fixture.</param>
    public FindingPriorityConformanceTests(LiveBackendFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task RealEmitter_PersistsTypedPriorityMembers_AndTheFindingsWireExposesThem()
    {
        using var provider = new SqliteDbProvider(new SqliteProviderOptions { DatabasePath = _fixture.DbPath });
        var audits = new SqlRepository<AuditDto>(provider);
        var findings = new SqlRepository<FindingDto>(provider);
        var suppressions = new SqlRepository<FindingSuppressionDto>(provider);
        var emitter = new FindingEmitter(suppressions, findings, new AuditRuleCatalog());
        var audit = await CreateAuditAsync(audits);
        var created = new List<FindingDto>();
        try
        {
            created.AddRange(await emitter.EmitAsync(audit.Id, _fixture.ProjectId,
            [
                // Catalog-driven: seeded priority 95 / difficulty medium.
                new FindingDraft(FindingRuleKeys.RedirectMatrixTargetMismatch, AuditCategory.Indexability, FindingSeverity.Warning,
                    null, "{\"detail\":\"mismatch\"}", null),
                // No catalog definition and no analyzer value: baseline nulls.
                new FindingDraft("custom.unregistered-rule", AuditCategory.Custom, FindingSeverity.Warning,
                    null, "{}", null),
                // Analyzer-supplied values win over the catalog.
                new FindingDraft(FindingRuleKeys.RedirectMatrixChainExceeded, AuditCategory.Indexability, FindingSeverity.Warning,
                    null, "{}", null, BusinessImportance: 12, RemediationEffort: FindingRemediationEffort.High),
            ]));

            JsonElement page = await Rest.GetDataAsync(_fixture.Http, $"/api/audits/{audit.Id}/findings?limit=50");
            var byRule = page.EnumerateArray().ToDictionary(row => row.GetProperty("ruleKey").GetString()!, StringComparer.Ordinal);

            JsonElement catalogFinding = byRule[FindingRuleKeys.RedirectMatrixTargetMismatch];
            Assert.Equal(95, catalogFinding.GetProperty("businessImportance").GetInt32());
            Assert.Equal("medium", catalogFinding.GetProperty("remediationEffort").GetString());
            // Baseline members stay intact.
            Assert.Equal("warning", catalogFinding.GetProperty("severity").GetString());
            Assert.Equal("indexability", catalogFinding.GetProperty("category").GetString());

            JsonElement baselineFinding = byRule["custom.unregistered-rule"];
            Assert.True(
                !baselineFinding.TryGetProperty("businessImportance", out JsonElement baselineImportance)
                    || baselineImportance.ValueKind == JsonValueKind.Null,
                "Baseline findings must not carry a business importance.");
            Assert.True(
                !baselineFinding.TryGetProperty("remediationEffort", out JsonElement baselineEffort)
                    || baselineEffort.ValueKind == JsonValueKind.Null,
                "Baseline findings must not carry a remediation effort.");

            JsonElement overrideFinding = byRule[FindingRuleKeys.RedirectMatrixChainExceeded];
            Assert.Equal(12, overrideFinding.GetProperty("businessImportance").GetInt32());
            Assert.Equal("high", overrideFinding.GetProperty("remediationEffort").GetString());

            // CR-020: the values are typed members, never free-form evidence JSON.
            var persisted = Assert.Single(created, f => f.RuleKey == FindingRuleKeys.RedirectMatrixTargetMismatch);
            using var evidence = JsonDocument.Parse(persisted.EvidenceJson);
            Assert.False(evidence.RootElement.TryGetProperty("priority", out _));
            Assert.False(evidence.RootElement.TryGetProperty("remediationDifficulty", out _));
            Assert.Equal(audit.Id, evidence.RootElement.GetProperty("firstSeenAuditId").GetInt64());

            // MCP wire: the high-severity-findings resource serializes the same
            // typed members (camelCase DTO projection, no bespoke shaping).
            var exchange = await _fixture.Mcp.ReadResourceAsync($"crawlforge://audits/{audit.Id}/high-severity-findings");
            Assert.False(exchange.IsError, $"MCP resource read failed: {exchange.ResponseJson}");
            var text = exchange.Result.GetProperty("contents")[0].GetProperty("text").GetString()!;
            using var mcpPayload = JsonDocument.Parse(text);
            var mcpFindings = mcpPayload.RootElement.GetProperty("findings");
            JsonElement mcpCatalog = default;
            foreach (var row in mcpFindings.EnumerateArray())
            {
                if (row.GetProperty("ruleKey").GetString() == FindingRuleKeys.RedirectMatrixTargetMismatch)
                {
                    mcpCatalog = row;
                }
            }

            Assert.Equal(JsonValueKind.Object, mcpCatalog.ValueKind);
            Assert.Equal(95, mcpCatalog.GetProperty("businessImportance").GetInt32());
            // The MCP surface serializes enums through JsonStringEnumConverter
            // (PascalCase member names), unlike the REST EnumWireNames vocabulary;
            // the semantic value is what the typed member must carry.
            Assert.Equal("medium", mcpCatalog.GetProperty("remediationEffort").GetString(), ignoreCase: true);
        }
        finally
        {
            foreach (var finding in created)
            {
                await findings.DeleteAsync(finding.Id);
            }

            await audits.DeleteAsync(audit.Id);
        }
    }

    [Fact]
    public async Task FindingsRoute_FiltersAndSortsByTheTypedMembers()
    {
        using var provider = new SqliteDbProvider(new SqliteProviderOptions { DatabasePath = _fixture.DbPath });
        var audits = new SqlRepository<AuditDto>(provider);
        var findings = new SqlRepository<FindingDto>(provider);
        var suppressions = new SqlRepository<FindingSuppressionDto>(provider);
        var emitter = new FindingEmitter(suppressions, findings, new AuditRuleCatalog());
        var audit = await CreateAuditAsync(audits);
        var created = new List<FindingDto>();
        try
        {
            created.AddRange(await emitter.EmitAsync(audit.Id, _fixture.ProjectId,
            [
                new FindingDraft(FindingRuleKeys.RedirectMatrixTargetMismatch, AuditCategory.Indexability, FindingSeverity.Warning,
                    null, "{}", null),                                   // importance 95, effort medium
                new FindingDraft(FindingRuleKeys.RedirectMatrixChainExceeded, AuditCategory.Indexability, FindingSeverity.Warning,
                    null, "{}", null),                                   // importance 70, effort low
                new FindingDraft("custom.unregistered-rule", AuditCategory.Custom, FindingSeverity.Warning,
                    null, "{}", null, BusinessImportance: 12, RemediationEffort: FindingRemediationEffort.High),
            ]));

            JsonElement byImportance = await Rest.GetDataAsync(_fixture.Http,
                $"/api/audits/{audit.Id}/findings?businessImportance=95");
            var importanceRow = Assert.Single(byImportance.EnumerateArray());
            Assert.Equal(FindingRuleKeys.RedirectMatrixTargetMismatch, importanceRow.GetProperty("ruleKey").GetString());

            JsonElement byEffort = await Rest.GetDataAsync(_fixture.Http,
                $"/api/audits/{audit.Id}/findings?remediationEffort=high");
            var effortRow = Assert.Single(byEffort.EnumerateArray());
            Assert.Equal("custom.unregistered-rule", effortRow.GetProperty("ruleKey").GetString());

            JsonElement sortedByImportance = await Rest.GetDataAsync(_fixture.Http,
                $"/api/audits/{audit.Id}/findings?sort=businessImportance&order=desc");
            Assert.Equal(
                [95, 70, 12],
                sortedByImportance.EnumerateArray().Select(row => row.GetProperty("businessImportance").GetInt32()).ToArray());

            JsonElement sortedByEffort = await Rest.GetDataAsync(_fixture.Http,
                $"/api/audits/{audit.Id}/findings?sort=remediationEffort&order=asc");
            Assert.Equal(
                ["low", "medium", "high"],
                sortedByEffort.EnumerateArray().Select(row => row.GetProperty("remediationEffort").GetString()!).ToArray());

            // Unknown values are validated against the typed vocabulary.
            var rejectedImportance = await Rest.SendAsync(_fixture.Http, "GET",
                $"/api/audits/{audit.Id}/findings?businessImportance=none");
            Assert.Equal(400, rejectedImportance.Status);
            Rest.AssertErrorEnvelope(rejectedImportance, "validation");

            var rejectedEffort = await Rest.SendAsync(_fixture.Http, "GET",
                $"/api/audits/{audit.Id}/findings?remediationEffort=colossal");
            Assert.Equal(400, rejectedEffort.Status);
            Rest.AssertErrorEnvelope(rejectedEffort, "validation");
        }
        finally
        {
            foreach (var finding in created)
            {
                await findings.DeleteAsync(finding.Id);
            }

            await audits.DeleteAsync(audit.Id);
        }
    }

    [Fact]
    public async Task FixtureDatabase_FreshMigration_HasNullableFindingPriorityColumnsAtVersion9()
    {
        await using var connection = new SqliteConnection($"Data Source={_fixture.DbPath}");
        await connection.OpenAsync();

        await using (var pragma = connection.CreateCommand())
        {
            pragma.CommandText = "PRAGMA table_info(findings);";
            await using var reader = await pragma.ExecuteReaderAsync();
            var found = new Dictionary<string, bool>(StringComparer.Ordinal);
            while (await reader.ReadAsync())
            {
                var name = reader.GetString(1);
                if (name is "business_importance" or "remediation_effort")
                {
                    found[name] = reader.GetInt32(3) == 0; // notnull = 0 → nullable.
                }
            }

            Assert.True(found.TryGetValue("business_importance", out var importanceNullable),
                "findings.business_importance must exist on the freshly migrated fixture DB.");
            Assert.True(importanceNullable);
            Assert.True(found.TryGetValue("remediation_effort", out var effortNullable),
                "findings.remediation_effort must exist on the freshly migrated fixture DB.");
            Assert.True(effortNullable);
        }

        await using var ledger = connection.CreateCommand();
        ledger.CommandText = "SELECT MAX(version) FROM schema_migrations;";
        Assert.Equal(9L, Convert.ToInt64(await ledger.ExecuteScalarAsync()));
    }

    private async Task<AuditDto> CreateAuditAsync(SqlRepository<AuditDto> audits) =>
        await audits.CreateAsync(new AuditDto(
            Id: 0,
            ProjectId: _fixture.ProjectId,
            ConfigurationId: _fixture.ConfigurationId,
            ConfigurationSnapshotJson: "{}",
            Status: AuditStatus.Completed,
            Phase: AuditPhase.Finished,
            StartedAt: DateTimeOffset.UtcNow,
            FinishedAt: DateTimeOffset.UtcNow,
            CountersJson: "{}",
            EngineVersion: "conformance-finding-priority",
            IsDeleted: false));
}
