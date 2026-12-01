using System.Text;
using System.Text.Json;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;
using CrawlForge.Crawler.Rendering;
using Microsoft.AspNetCore.Mvc;

namespace CrawlForge.Api.Controllers;

/// <summary>
/// Additive (WP-10-A2, D-023): read-only per-URL render-artifact route backing
/// the UI-13 rendered tab (architecture 06/02 §8.2, 06/04 §1/§4). Every payload
/// is a projection of artifacts the capture path already stored through the
/// content store; this controller performs no writes and starts no rendering.
/// The 404 envelopes are deliberately identical to the sibling URL-detail
/// route (<see cref="AuditExplorerController.GetUrlDetailAsync"/>).
/// </summary>
[Route("api/audits")]
public sealed class AuditArtifactsController : ApiControllerBase
{
    private const int MaxArtifactsPerUrl = 100;

    private readonly IReadRepository<AuditDto> _audits;
    private readonly IReadRepository<UrlRecordDto> _urls;
    private readonly IReadRepository<ContentArtifactDto> _artifacts;
    private readonly IContentStore _contentStore;

    /// <summary>Creates the controller.</summary>
    /// <param name="audits">Audit read repository.</param>
    /// <param name="urls">URL record read repository.</param>
    /// <param name="artifacts">Content-artifact index read repository.</param>
    /// <param name="contentStore">Content store (read-only use here).</param>
    public AuditArtifactsController(
        IReadRepository<AuditDto> audits,
        IReadRepository<UrlRecordDto> urls,
        IReadRepository<ContentArtifactDto> artifacts,
        IContentStore contentStore)
    {
        _audits = audits;
        _urls = urls;
        _artifacts = artifacts;
        _contentStore = contentStore;
    }

    /// <summary>
    /// Reads the stored render artifacts of one URL: rendered DOM, screenshot,
    /// console messages, network waterfall, plus capture provenance and browser
    /// identity from the URL record. Missing artifacts are null.
    /// </summary>
    /// <param name="id">Audit identifier.</param>
    /// <param name="urlId">URL record identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Enveloped artifact projection.</returns>
    [HttpGet("{id:long}/urls/{urlId:long}/artifacts")]
    public async Task<ObjectResult> GetUrlArtifactsAsync(long id, long urlId, CancellationToken cancellationToken)
    {
        // Same existence checks / messages as AuditExplorerController.GetUrlDetailAsync.
        if (await _audits.GetByIdAsync(id, cancellationToken) is null)
        {
            return NotFoundError($"Audit {id} does not exist.");
        }

        var url = await _urls.GetByIdAsync(urlId, cancellationToken);
        if (url is null || url.AuditId != id)
        {
            return NotFoundError($"URL {urlId} does not exist in audit {id}.");
        }

        var artifacts = await _artifacts.ListAsync(
            new ListQuery(
                0,
                MaxArtifactsPerUrl,
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["auditId"] = id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["urlId"] = urlId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                }),
            cancellationToken);

        string? renderedDom = null;
        string? screenshotBase64 = null;
        IReadOnlyList<ConsoleMessageWire>? consoleMessages = null;
        IReadOnlyList<RenderedNetworkEntry>? networkWaterfall = null;

        foreach (var artifact in artifacts.Items)
        {
            switch (artifact.Kind)
            {
                case ContentArtifactKind.RenderedDom when renderedDom is null:
                    renderedDom = await ReadTextAsync(artifact, cancellationToken);
                    break;
                case ContentArtifactKind.Screenshot when screenshotBase64 is null:
                    screenshotBase64 = await ReadBase64Async(artifact, cancellationToken);
                    break;
                case ContentArtifactKind.ConsoleLog when consoleMessages is null:
                    consoleMessages = await ReadJsonArrayAsync<ConsoleMessageWire>(artifact, cancellationToken);
                    break;
                case ContentArtifactKind.NetworkWaterfall when networkWaterfall is null:
                    networkWaterfall = await ReadJsonArrayAsync<RenderedNetworkEntry>(artifact, cancellationToken);
                    break;
            }
        }

        var wire = new UrlArtifactsWire(
            renderedDom,
            screenshotBase64,
            consoleMessages,
            networkWaterfall,
            url.CaptureSource is { } capture ? ApiEnumConverter<CaptureSource>.ToWireValue(capture) : null,
            AuditWireMapper.ToRenderBrowserWire(url.RenderBrowserProduct, url.RenderBrowserVersion));

        return OkEnvelope(wire);
    }

    /// <summary>
    /// Reads the non-crawlable navigation inventory of an audit (additive route
    /// <c>audits.getNavigationInventory</c>, WP-11-A1/D-028 R3; FS-CRAWL-001
    /// §5.6.4/§7.19, CAP-A-X17; UI-12/13). Every stored
    /// <see cref="ContentArtifactKind.NavigationInventory"/> artifact's rows are
    /// concatenated and paged (offset/limit). This is a read-only projection of
    /// artifacts the click-discovery producer (WP-11-02/05) stored through the
    /// content store; the route performs no writes and starts no rendering. The
    /// 404 envelope is identical to the sibling URL-detail/artifact routes.
    /// </summary>
    /// <param name="id">Audit identifier.</param>
    /// <param name="offset">Page offset.</param>
    /// <param name="limit">Page size.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Enveloped, paged navigation-inventory rows.</returns>
    [HttpGet("{id:long}/navigation-inventory")]
    public async Task<ObjectResult> GetNavigationInventoryAsync(
        long id,
        [FromQuery] int offset = 0,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
    {
        if (await _audits.GetByIdAsync(id, cancellationToken) is null)
        {
            return NotFoundError($"Audit {id} does not exist.");
        }

        // Gather every NavigationInventory artifact of the audit (paged through
        // the index so a large audit is never silently truncated), deserializing
        // each stored camelCase array into the locked row shape.
        var filters = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["auditId"] = id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["kind"] = nameof(ContentArtifactKind.NavigationInventory),
        };
        var rows = new List<NavigationInventoryRow>();
        var artifactOffset = 0;
        while (true)
        {
            var artifactPage = await _artifacts.ListAsync(
                BindListQuery(artifactOffset, MaxPageSize, null, false, filters), cancellationToken);
            foreach (var artifact in artifactPage.Items)
            {
                if (await ReadJsonArrayAsync<NavigationInventoryRow>(artifact, cancellationToken) is { } stored)
                {
                    rows.AddRange(stored);
                }
            }

            artifactOffset += artifactPage.Items.Count;
            if (artifactPage.Items.Count == 0 || artifactOffset >= artifactPage.TotalCount)
            {
                break;
            }
        }

        var query = BindListQuery(offset, limit, null, false);
        var pageRows = rows.Skip(query.Offset).Take(query.Limit).ToList();
        return OkEnvelope(pageRows, new PaginationMetadata(query.Offset, query.Limit, rows.Count));
    }

    private async Task<string?> ReadTextAsync(ContentArtifactDto artifact, CancellationToken cancellationToken)
    {
        await using var stream = await _contentStore.OpenReadAsync(artifact.StorageKey, cancellationToken);
        if (stream is null)
        {
            return null;
        }

        using var reader = new StreamReader(stream, Encoding.UTF8);
        return await reader.ReadToEndAsync(cancellationToken);
    }

    private async Task<string?> ReadBase64Async(ContentArtifactDto artifact, CancellationToken cancellationToken)
    {
        await using var stream = await _contentStore.OpenReadAsync(artifact.StorageKey, cancellationToken);
        if (stream is null)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        return Convert.ToBase64String(buffer.ToArray());
    }

    private async Task<IReadOnlyList<T>?> ReadJsonArrayAsync<T>(ContentArtifactDto artifact, CancellationToken cancellationToken)
        where T : class
    {
        await using var stream = await _contentStore.OpenReadAsync(artifact.StorageKey, cancellationToken);
        if (stream is null)
        {
            return null;
        }

        try
        {
            // The producer's serializer options (camelCase) are the read authority:
            // the same options the waterfall writer used to persist the array.
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var json = await reader.ReadToEndAsync(cancellationToken);
            return JsonSerializer.Deserialize<List<T>>(json, NetworkWaterfallArtifactWriter.JsonOptions) is { } entries
                ? entries
                : null;
        }
        catch (JsonException)
        {
            // A corrupt/stale stored payload is reported honestly as not captured.
            return null;
        }
    }
}
