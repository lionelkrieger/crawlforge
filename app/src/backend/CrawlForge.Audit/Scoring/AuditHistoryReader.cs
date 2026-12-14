using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;

namespace CrawlForge.Audit.Scoring;

/// <summary>
/// Audit-history and score-trend read model (FS-CRAWL-001 §8.1/§8.2 "Scores"
/// cross-audit trend; §9.5 retention visibility). Reads the stored
/// <c>audits</c> rows and their <c>audit_scores</c> snapshots for one project
/// and assembles both the history list and the chronological score trend.
/// Fully offline — no URL is fetched, no content artifact is required, and no
/// row is recomputed; the trend is exactly the persisted, comparable scores.
/// </summary>
public sealed class AuditHistoryReader
{
    private readonly IDbProvider _provider;

    /// <summary>Creates the reader over the configured database provider.</summary>
    /// <param name="provider">Database provider (SQLite or MySQL).</param>
    public AuditHistoryReader(IDbProvider provider)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
    }

    /// <summary>
    /// Reads the audit history and score trend of one project, oldest first.
    /// </summary>
    /// <param name="projectId">Owning project reference.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The history rows and score trend.</returns>
    public async Task<AuditHistoryResult> ReadProjectHistoryAsync(
        long projectId,
        CancellationToken cancellationToken = default)
    {
        var audits = await ReadAuditsAsync(projectId, cancellationToken);

        var entries = new List<AuditHistoryEntry>(audits.Count);
        var trend = new List<AuditScoreTrendPoint>();
        foreach (var audit in audits)
        {
            var scores = await ReadScoresAsync(audit.AuditId, cancellationToken);
            var overall = scores.FirstOrDefault(s => s.Category is null);
            var categories = scores
                .Where(s => s.Category is { } category)
                .OrderBy(s => s.Category)
                .Select(s => new AuditCategoryScore(
                    s.Category!.Value,
                    s.Score,
                    s.ErrorCount + s.WarningCount + s.NoticeCount + s.PassCount))
                .ToArray();

            entries.Add(new AuditHistoryEntry(
                audit.AuditId,
                audit.ProjectId,
                audit.Status,
                audit.StartedAt,
                audit.CompletedAt,
                ParseCounters(audit.CountersJson),
                overall?.Score,
                categories));

            if (overall is not null && audit.StartedAt is { } startedAt)
            {
                trend.Add(new AuditScoreTrendPoint(audit.AuditId, startedAt, overall.Score, categories));
            }
        }

        return new AuditHistoryResult(projectId, entries, trend);
    }

    private async Task<IReadOnlyList<AuditRow>> ReadAuditsAsync(long projectId, CancellationToken cancellationToken)
    {
        var rows = new List<AuditRow>();
        await using var connection = await _provider.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT id, project_id, status, started_at, finished_at, counters_json " +
            "FROM audits WHERE project_id = @projectId AND is_deleted = 0";
        AddParameter(command, "@projectId", projectId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(new AuditRow(
                reader.GetInt64(0),
                reader.GetInt64(1),
                (AuditStatus)reader.GetInt32(2),
                ReadTimestamp(reader, 3),
                ReadTimestamp(reader, 4),
                reader.IsDBNull(5) ? null : reader.GetString(5)));
        }

        return rows
            .OrderBy(row => row.StartedAt ?? DateTimeOffset.MaxValue)
            .ThenBy(row => row.AuditId)
            .ToArray();
    }

    private async Task<IReadOnlyList<AuditScoreDto>> ReadScoresAsync(long auditId, CancellationToken cancellationToken)
    {
        var scores = new List<AuditScoreDto>();
        await using var connection = await _provider.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT id, category, score, error_count, warning_count, notice_count, pass_count " +
            "FROM audit_scores WHERE audit_id = @auditId";
        AddParameter(command, "@auditId", auditId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            scores.Add(new AuditScoreDto(
                reader.GetInt64(0),
                auditId,
                reader.IsDBNull(1) ? null : (AuditCategory)reader.GetInt32(1),
                reader.GetDouble(2),
                reader.GetInt32(3),
                reader.GetInt32(4),
                reader.GetInt32(5),
                reader.GetInt32(6)));
        }

        return scores;
    }

    private static DateTimeOffset? ReadTimestamp(DbDataReader reader, int ordinal)
    {
        if (reader.IsDBNull(ordinal))
        {
            return null;
        }

        var text = reader.GetString(ordinal);
        return DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
    }

    /// <summary>
    /// Parses the stored counters payload onto the consumer wire keys,
    /// mirroring <c>AuditWireMapper.ParseCounters</c> (engine producer keys
    /// <c>discovered/fetched/failed</c> → wire <c>queued/fetched/error</c>;
    /// legacy wire keys stay accepted; <c>analyzed</c> has no wire field).
    /// </summary>
    /// <param name="countersJson">Stored counters payload.</param>
    /// <returns>The consumer-key counters.</returns>
    public static AuditCountersSnapshot ParseCounters(string? countersJson)
    {
        JsonObject counters;
        try
        {
            counters = JsonNode.Parse(countersJson ?? "{}") as JsonObject ?? new JsonObject();
        }
        catch (JsonException)
        {
            counters = new JsonObject();
        }

        return new AuditCountersSnapshot(
            ReadCounter(counters, "discovered", "queued"),
            ReadCounter(counters, "fetched"),
            ReadCounter(counters, "failed", "error"),
            ReadCounter(counters, "blocked"),
            ReadOptionalCounter(counters, "wafBlocked"));
    }

    private static long ReadCounter(JsonObject counters, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (counters[key] is { } node && node.GetValueKind() == JsonValueKind.Number)
            {
                return node.GetValue<long>();
            }
        }

        return 0;
    }

    private static long? ReadOptionalCounter(JsonObject counters, string key) =>
        counters[key] is { } node && node.GetValueKind() == JsonValueKind.Number
            ? node.GetValue<long>()
            : null;

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private sealed record AuditRow(
        long AuditId,
        long ProjectId,
        AuditStatus Status,
        DateTimeOffset? StartedAt,
        DateTimeOffset? CompletedAt,
        string? CountersJson);
}
