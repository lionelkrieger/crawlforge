using System.Globalization;
using System.Text;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;

namespace CrawlForge.Crawler.Politeness;

/// <summary>
/// Last successfully fetched robots.txt copy from an earlier audit of the same
/// project (§4.4.1 condition 2). The body is stored as the additive
/// <see cref="ContentArtifactKind.RobotsTxt"/> artifact attached to a
/// materialized <c>/robots.txt</c> url_record; <paramref name="FetchedAt"/> is
/// the date of the copy recorded on the unreachable finding.
/// </summary>
/// <param name="Host">Host the copy belongs to.</param>
/// <param name="Body">Raw robots.txt body.</param>
/// <param name="FetchedAt">Audit timestamp of the copy (finished_at, else started_at).</param>
/// <param name="AuditId">Audit that fetched the copy.</param>
/// <param name="RobotsUrlId">Materialized <c>/robots.txt</c> url_record holding the artifact.</param>
public sealed record RobotsLastGood(
    string Host,
    string Body,
    DateTimeOffset FetchedAt,
    long AuditId,
    long RobotsUrlId);

/// <summary>
/// Resolves the last-good robots.txt copy for a host from an earlier audit of
/// the same project (§4.4.1 condition 2). Implementations return the newest
/// stored copy; the caller applies the 30-day window
/// (<see cref="RobotsLastGoodPolicy"/>) and records the copy date.
/// </summary>
public interface IRobotsLastGoodStore
{
    /// <summary>
    /// Finds the newest stored robots.txt copy for a host from an earlier audit
    /// of the same project.
    /// </summary>
    /// <param name="currentAuditId">Audit being executed (excluded from the lookup).</param>
    /// <param name="host">Normalized host.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The newest copy, or null when none is stored.</returns>
    Task<RobotsLastGood?> FindAsync(long currentAuditId, string host, CancellationToken cancellationToken = default);
}

/// <summary>
/// Persists a fetched robots.txt body as the additive
/// <see cref="ContentArtifactKind.RobotsTxt"/> content artifact attached to the
/// materialized <c>/robots.txt</c> url_record (§4.4.1 condition 1; no migration,
/// no nullable url_id).
/// </summary>
public static class RobotsArtifactWriter
{
    /// <summary>Stores one robots.txt body and returns its artifact index row.</summary>
    /// <param name="contentStore">Compressed content store.</param>
    /// <param name="auditId">Audit identifier.</param>
    /// <param name="robotsUrlId">Materialized <c>/robots.txt</c> url_record identifier.</param>
    /// <param name="body">Raw robots.txt body.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The persisted artifact index row.</returns>
    public static async Task<ContentArtifactDto> PersistAsync(
        IContentStore contentStore,
        long auditId,
        long robotsUrlId,
        string body,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contentStore);
        ArgumentNullException.ThrowIfNull(body);

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(body));
        return await contentStore
            .PutAsync(auditId, robotsUrlId, ContentArtifactKind.RobotsTxt, stream, cancellationToken)
            .ConfigureAwait(false);
    }
}

/// <summary>
/// Database-backed last-good robots lookup over the content-artifact index
/// (§4.4.1 conditions 1-2). Reads the newest <see cref="ContentArtifactKind.RobotsTxt"/>
/// artifact for the host from an earlier audit of the same project and returns
/// its body with the audit's finished_at/started_at as the copy date.
/// </summary>
public sealed class ContentStoreRobotsLastGoodStore : IRobotsLastGoodStore
{
    private readonly IDbProvider _provider;
    private readonly IContentStore _contentStore;

    /// <summary>Creates the lookup over the database provider and content store.</summary>
    /// <param name="provider">Database provider.</param>
    /// <param name="contentStore">Compressed content store holding the robots bodies.</param>
    public ContentStoreRobotsLastGoodStore(IDbProvider provider, IContentStore contentStore)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _contentStore = contentStore ?? throw new ArgumentNullException(nameof(contentStore));
    }

    /// <inheritdoc/>
    public async Task<RobotsLastGood?> FindAsync(long currentAuditId, string host, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);

        string? storageKey;
        long auditId;
        long robotsUrlId;
        DateTimeOffset fetchedAt;
        await using (var connection = await _provider.OpenConnectionAsync(cancellationToken).ConfigureAwait(false))
        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                "SELECT ca.storage_key, ur.audit_id, ur.id, COALESCE(a.finished_at, a.started_at) " +
                "FROM url_records ur " +
                "JOIN audits a ON a.id = ur.audit_id " +
                "JOIN content_artifacts ca ON ca.audit_id = ur.audit_id AND ca.url_id = ur.id AND ca.kind = @kind " +
                "JOIN audits current_audit ON current_audit.id = @currentAuditId " +
                "WHERE current_audit.project_id = a.project_id " +
                "AND ur.audit_id <> @currentAuditId " +
                "AND ur.host = @host " +
                "AND ur.final_status_code = 200 " +
                "ORDER BY COALESCE(a.finished_at, a.started_at) DESC " +
                "LIMIT 1";
            AddParameter(command, "@kind", (int)ContentArtifactKind.RobotsTxt);
            AddParameter(command, "@currentAuditId", currentAuditId);
            AddParameter(command, "@host", host);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                return null;
            }

            storageKey = reader.IsDBNull(0) ? null : reader.GetString(0);
            auditId = reader.GetInt64(1);
            robotsUrlId = reader.GetInt64(2);
            fetchedAt = reader.IsDBNull(3)
                ? DateTimeOffset.MinValue
                : ParseTimestamp(reader.GetValue(3));
        }

        if (storageKey is null)
        {
            return null;
        }

        await using var stream = await _contentStore.OpenReadAsync(storageKey, cancellationToken).ConfigureAwait(false);
        if (stream is null)
        {
            return null;
        }

        using var readerStream = new StreamReader(stream, Encoding.UTF8);
        var body = await readerStream.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        return new RobotsLastGood(host, body, fetchedAt, auditId, robotsUrlId);
    }

    private static DateTimeOffset ParseTimestamp(object value) => value switch
    {
        DateTimeOffset offset => offset,
        DateTime dateTime => new DateTimeOffset(DateTime.SpecifyKind(dateTime, DateTimeKind.Utc)),
        string text when DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed) => parsed,
        _ => DateTimeOffset.MinValue,
    };

    private static void AddParameter(System.Data.Common.DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
