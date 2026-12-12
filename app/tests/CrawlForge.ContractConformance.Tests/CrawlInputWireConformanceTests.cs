using System.Text.Json;
using System.Text.Json.Nodes;
using CrawlForge.ContractConformance.Tests.Harness;
using CrawlForge.Contracts.Audit;
using Xunit;

namespace CrawlForge.ContractConformance.Tests;

/// <summary>
/// WP-12-A1 (D-041/CR-032) audit-start crawl-input wire conformance. The
/// producer is the REAL start route (POST /api/audits → validation →
/// AuditStartRequest carrier → the EXISTING audits.configuration_snapshot_json
/// column, no new audit column); the consumer is the REAL stored snapshot read
/// back from the scratch database. The additive listBounded selector requires a
/// URL list, is persisted additively, and an absent member preserves the frozen
/// list-only baseline.
/// </summary>
[Collection(LiveBackendCollection.Name)]
public sealed class CrawlInputWireConformanceTests
{
    private readonly LiveBackendFixture _fixture;

    /// <summary>Creates the suite over the shared live backend.</summary>
    /// <param name="fixture">Shared live-backend fixture.</param>
    public CrawlInputWireConformanceTests(LiveBackendFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task ListBoundedWithUrlList_IsPersistedInTheExistingSnapshotColumn()
    {
        var start = await Rest.SendAsync(_fixture.Http, "POST", "/api/audits", new
        {
            configurationId = _fixture.ConfigurationId.ToString(),
            urlList = new[] { FixtureSite.BaseUrl + "/", FixtureSite.BaseUrl + "/pages/noindex.html" },
            listMode = true,
            listBounded = true,
            limitOverrides = new { maxUrls = 2, maxDepth = 1, maxDurationSeconds = 60 },
        });
        Assert.Equal(201, start.Status);
        var auditId = long.Parse(start.Root.GetProperty("data").GetProperty("auditId").GetString()!);
        try
        {
            var snapshot = ReadSnapshot(auditId);
            Assert.True(snapshot[AuditSnapshotDocument.ListBounded]!.GetValue<bool>());

            // The frozen list-mode carriers are untouched: row columns stay the
            // list-mode source (no new column), the snapshot keeps its existing
            // frozen members.
            var row = ReadListRow(auditId);
            Assert.True(row.IsListMode);
            Assert.Equal(JsonValueKind.Array, JsonNode.Parse(row.UrlListJson!)!.GetValueKind());
        }
        finally
        {
            await CancelAsync(auditId);
        }
    }

    [Fact]
    public async Task ListBoundedWithoutUrlList_IsAValidationError()
    {
        var start = await Rest.SendAsync(_fixture.Http, "POST", "/api/audits", new
        {
            configurationId = _fixture.ConfigurationId.ToString(),
            listBounded = true,
        });
        Assert.Equal(400, start.Status);
        Assert.Equal("validation", start.Root.GetProperty("error").GetProperty("code").GetString());
        Assert.True(start.Root.GetProperty("error").GetProperty("fieldErrors").TryGetProperty("urlList", out _));
    }

    [Fact]
    public async Task AbsentListBounded_PreservesTheListOnlyBaseline()
    {
        var start = await Rest.SendAsync(_fixture.Http, "POST", "/api/audits", new
        {
            configurationId = _fixture.ConfigurationId.ToString(),
            urlList = new[] { FixtureSite.BaseUrl + "/" },
            listMode = true,
            limitOverrides = new { maxUrls = 1, maxDepth = 1, maxDurationSeconds = 60 },
        });
        Assert.Equal(201, start.Status);
        var auditId = long.Parse(start.Root.GetProperty("data").GetProperty("auditId").GetString()!);
        try
        {
            // Additive-only: no marker is written, the resolver keeps list-only.
            var snapshot = ReadSnapshot(auditId);
            Assert.False(snapshot.ContainsKey(AuditSnapshotDocument.ListBounded));
            Assert.True(ReadListRow(auditId).IsListMode);
        }
        finally
        {
            await CancelAsync(auditId);
        }
    }

    /// <summary>Reads and parses the persisted audit snapshot from the scratch DB.</summary>
    private JsonObject ReadSnapshot(long auditId)
    {
        var stored = _fixture.Db.Scalar(
            "SELECT configuration_snapshot_json FROM audits WHERE id = @id",
            new Dictionary<string, object?> { ["@id"] = auditId }) as string;
        Assert.False(string.IsNullOrWhiteSpace(stored));
        return JsonNode.Parse(stored!)!.AsObject();
    }

    /// <summary>Reads the frozen list-mode row carriers from the scratch DB.</summary>
    private (bool IsListMode, string? UrlListJson) ReadListRow(long auditId)
    {
        var rows = _fixture.Db.Query(
            "SELECT is_list_mode, url_list_json FROM audits WHERE id = @id",
            reader => (
                IsListMode: !reader.IsDBNull(0) && reader.GetBoolean(0),
                UrlListJson: reader.IsDBNull(1) ? null : reader.GetString(1)),
            new Dictionary<string, object?> { ["@id"] = auditId });
        return Assert.Single(rows);
    }

    private async Task CancelAsync(long auditId) =>
        await Rest.SendAsync(_fixture.Http, "POST", $"/api/audits/{auditId}/cancel", new { });
}
