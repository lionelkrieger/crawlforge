using System.Globalization;
using System.Text.Json;
using CrawlForge.Contracts.Api;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;

namespace CrawlForge.Intelligence.MarTech;

/// <summary>Shared REST/MCP read model for existing local dataLayer observations.</summary>
/// <param name="elements">Legacy persisted per-URL element inventory.</param>
/// <param name="artifacts">Persisted per-URL artifact index.</param>
/// <param name="contentStore">Read access to capture artifacts.</param>
public sealed class AnalyticsDataLayerReadModel(
    IReadRepository<UrlElementDto> elements,
    IReadRepository<ContentArtifactDto> artifacts,
    IContentStore contentStore)
{
    private static readonly JsonSerializerOptions InspectionJson = new(JsonSerializerDefaults.Web);

    /// <summary>Reads the runtime snapshot, or older script inspection, for an already authorized URL.</summary>
    public async Task<AnalyticsDataLayerWire?> ReadAsync(UrlRecordDto url, CancellationToken cancellationToken)
    {
        var urlId = url.Id.ToString(CultureInfo.InvariantCulture);
        var runtime = await ReadRuntimeAsync(url, urlId, cancellationToken);
        if (runtime is not null)
        {
            return runtime;
        }

        var rows = await elements.ListAsync(new ListQuery(0, 1, new Dictionary<string, string>
        {
            ["urlId"] = urlId,
            ["elementGroup"] = ElementGroups.DataLayerSnapshot,
        }), cancellationToken);
        var row = rows.Items.FirstOrDefault();
        if (row is null) return null;

        try
        {
            using var payload = JsonDocument.Parse(row.PayloadJson);
            if (payload.RootElement.ValueKind != JsonValueKind.Object
                || !payload.RootElement.TryGetProperty("inspection", out var evidence))
            {
                return null;
            }

            var inspection = evidence.Deserialize<DataLayerInspectionWire>(InspectionJson);
            return inspection is { Source: not null, Events: not null }
                ? new AnalyticsDataLayerWire(urlId, url.CanonicalUrl, inspection.Source, inspection.Truncated, inspection.Events)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<AnalyticsDataLayerWire?> ReadRuntimeAsync(UrlRecordDto url, string urlId, CancellationToken cancellationToken)
    {
        var result = await artifacts.ListAsync(new ListQuery(0, 1, new Dictionary<string, string>
        {
            ["auditId"] = url.AuditId.ToString(CultureInfo.InvariantCulture),
            ["urlId"] = urlId,
            ["kind"] = ((int)ContentArtifactKind.RenderedDataLayer).ToString(CultureInfo.InvariantCulture),
        }), cancellationToken);
        if (result.Items.FirstOrDefault(item => item.Kind == ContentArtifactKind.RenderedDataLayer)
            is not { SizeBytes: > 0 and <= 128 * 1024 } artifact)
        {
            return null;
        }

        try
        {
            await using var stream = await contentStore.OpenReadAsync(artifact.StorageKey, cancellationToken);
            if (stream is null) return null;
            var data = await JsonSerializer.DeserializeAsync<RenderedDataLayerSnapshot>(stream, InspectionJson, cancellationToken);
            if (data?.Events is null) return null;
            var events = data.Events.Where(item => item is { Sequence: >= 0 and < 100, Name.Length: > 0 and <= 128 })
                .Take(100).Select(item => new AnalyticsDataLayerEventWire(item.Sequence, item.Name, string.Empty, true)).ToArray();
            return new AnalyticsDataLayerWire(urlId, url.CanonicalUrl, "runtime", data.Truncated, events);
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return null;
        }
    }

    private sealed record DataLayerInspectionWire(string Source, bool Truncated, IReadOnlyList<AnalyticsDataLayerEventWire> Events);
}
