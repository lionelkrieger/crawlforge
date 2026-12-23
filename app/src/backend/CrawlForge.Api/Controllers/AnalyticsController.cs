using CrawlForge.Contracts.Api;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;
using CrawlForge.Intelligence.MarTech;
using Microsoft.AspNetCore.Mvc;

namespace CrawlForge.Api.Controllers;

/// <summary>
/// MarTech analytics explorer (FS-CRAWL-002 §14.5): tag inventory, consent
/// rollup, analytics findings, and per-container coverage across indexable
/// pages. All reads are local projections of persisted detections.
/// </summary>
[Route("api/audits")]
public sealed class AnalyticsController : ApiControllerBase
{
    /// <summary>
    /// Page size used when a route must read a whole population. The repository
    /// clamps every list query to 10,000 rows, so an uncapped count reads windows
    /// of this size until the audit's own total is reached.
    /// </summary>
    private const int FullScanPageSize = 10_000;

    private readonly IReadRepository<AnalyticsDetectionDto> _detections;
    private readonly IReadRepository<FindingDto> _findings;
    private readonly IReadRepository<UrlRecordDto> _urls;
    private readonly IReadRepository<AuditDto> _audits;
    private readonly AnalyticsDataLayerReadModel _dataLayer;

    /// <summary>Creates the controller.</summary>
    /// <param name="detections">Analytics detection read repository.</param>
    /// <param name="findings">Finding read repository.</param>
    /// <param name="urls">URL read repository.</param>
    /// <param name="audits">Audit read repository.</param>
    /// <param name="elements">Persisted per-URL element inventory.</param>
    /// <param name="artifacts">Persisted per-URL artifact index.</param>
    /// <param name="contentStore">Read access to capture artifacts.</param>
    public AnalyticsController(
        IReadRepository<AnalyticsDetectionDto> detections,
        IReadRepository<FindingDto> findings,
        IReadRepository<UrlRecordDto> urls,
        IReadRepository<AuditDto> audits,
        IReadRepository<UrlElementDto> elements,
        IReadRepository<ContentArtifactDto> artifacts,
        IContentStore contentStore)
    {
        _detections = detections;
        _findings = findings;
        _urls = urls;
        _audits = audits;
        _dataLayer = new AnalyticsDataLayerReadModel(elements, artifacts, contentStore);
    }

    /// <summary>Returns the tag inventory, consent rollup, and analytics findings.</summary>
    /// <param name="id">Audit identifier.</param>
    /// <param name="view">View selector (tags/consent/findings); advisory.</param>
    /// <param name="containerId">Container filter.</param>
    /// <param name="urlId">Optional URL to read recorded dataLayer events for.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The analytics response.</returns>
    [HttpGet("{id:long}/analytics")]
    public async Task<IActionResult> Analytics(
        long id,
        [FromQuery] string? view = null,
        [FromQuery] string? containerId = null,
        [FromQuery] long? urlId = null,
        CancellationToken cancellationToken = default)
    {
        if (await _audits.GetByIdAsync(id, cancellationToken) is null)
        {
            return NotFoundError($"Audit '{id}' was not found.");
        }

        if (view is not null && view is not ("tags" or "consent" or "findings"))
        {
            return ValidationError($"Unknown view '{view}'.", [new ApiFieldError("view", "Use tags, consent, or findings.")]);
        }

        AnalyticsDataLayerWire? dataLayer = null;
        if (urlId is { } requestedUrlId)
        {
            var url = await _urls.GetByIdAsync(requestedUrlId, cancellationToken);
            if (url is null || url.AuditId != id)
            {
                return NotFoundError($"URL '{requestedUrlId}' was not found in audit '{id}'.");
            }

            dataLayer = await _dataLayer.ReadAsync(url, cancellationToken);
        }

        var detections = await _detections.ListAsync(new ListQuery(0, 10_000, new Dictionary<string, string> { ["auditId"] = id.ToString() }), cancellationToken);
        var filtered = containerId is null
            ? detections.Items
            : detections.Items.Where(d => string.Equals(d.ContainerId, containerId, StringComparison.Ordinal)).ToList();

        var tags = filtered
            .GroupBy(d => (d.Vendor, d.ContainerId, d.DetectionSource))
            .Select(g => new AnalyticsTagWire(
                g.Key.Vendor,
                g.Key.ContainerId,
                g.Key.DetectionSource,
                null,
                g.Count()))
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .ToList();

        var consent = BuildConsent(detections.Items);
        var findingsPage = await _findings.ListAsync(new ListQuery(0, 10_000, new Dictionary<string, string>
        {
            ["auditId"] = id.ToString(),
            ["category"] = ((int)AuditCategory.AnalyticsTagging).ToString(),
        }), cancellationToken);
        var findings = findingsPage.Items.Select(AuditWireMapper.ToFinding).ToList();

        return OkEnvelope(new AnalyticsResponseWire(tags, consent, findings) { DataLayer = dataLayer });
    }

    /// <summary>
    /// Returns per-container coverage across the audit's indexable pages. Both
    /// numbers cover the same population: the denominator is every indexable URL
    /// of the audit and the numerator is every distinct indexable URL carrying the
    /// container, so neither list is a capped sample (D-072). A container observed
    /// only on non-indexable pages keeps its row and reports zero indexable pages
    /// with it; rows are never dropped for having no indexable coverage.
    /// </summary>
    /// <param name="id">Audit identifier.</param>
    /// <param name="containerId">Container filter.</param>
    /// <param name="offset">Page offset.</param>
    /// <param name="limit">Page size.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Paged container coverage rows.</returns>
    [HttpGet("{id:long}/analytics/coverage")]
    public async Task<IActionResult> Coverage(
        long id,
        [FromQuery] string? containerId = null,
        [FromQuery] int offset = 0,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
    {
        if (await _audits.GetByIdAsync(id, cancellationToken) is null)
        {
            return NotFoundError($"Audit '{id}' was not found.");
        }

        var urlFilters = new Dictionary<string, string> { ["auditId"] = id.ToString() };
        var urls = await ReadAllAsync(_urls, urlFilters, cancellationToken);
        var indexableUrlIds = urls.Where(u => u.IsIndexable).Select(u => u.Id).ToHashSet();
        var indexablePages = indexableUrlIds.Count;
        var detections = await ReadAllAsync(_detections, urlFilters, cancellationToken);

        var coverage = detections
            .Where(d => d.ContainerId is not null)
            .Where(d => containerId is null || string.Equals(d.ContainerId, containerId, StringComparison.Ordinal))
            .GroupBy(d => d.ContainerId!, StringComparer.Ordinal)
            .Select(g =>
            {
                var pagesWithContainer = g
                    .Where(d => indexableUrlIds.Contains(d.UrlId))
                    .Select(d => d.UrlId)
                    .Distinct()
                    .Count();
                return new ContainerCoverageWire(
                    g.Key,
                    null,
                    indexablePages,
                    pagesWithContainer,
                    indexablePages > 0 ? (double)pagesWithContainer / indexablePages : 0.0);
            })
            .OrderBy(c => c.ContainerId, StringComparer.Ordinal)
            .ToList();

        var page = coverage.Skip(Math.Max(0, offset)).Take(Math.Clamp(limit, 1, MaxPageSize)).ToList();
        return OkEnvelope(page, new PaginationMetadata(Math.Max(0, offset), Math.Clamp(limit, 1, MaxPageSize), coverage.Count));
    }

    private static AnalyticsConsentSummaryWire BuildConsent(IReadOnlyList<AnalyticsDetectionDto> detections)
    {
        var consentDetections = detections
            .Where(d => d.Vendor.Contains("consent", StringComparison.OrdinalIgnoreCase)
                || (d.Placement?.Contains("consent", StringComparison.OrdinalIgnoreCase) ?? false))
            .ToList();
        var pagesWithConsent = consentDetections.Select(d => d.UrlId).Distinct().Count();
        var distinctPages = detections.Select(d => d.UrlId).Distinct().Count();
        return new AnalyticsConsentSummaryWire(
            consentDetections.Count > 0,
            detections.Any(d => string.Equals(d.DetectionSource, "proxy", StringComparison.OrdinalIgnoreCase)),
            pagesWithConsent,
            Math.Max(0, distinctPages - pagesWithConsent));
    }

    /// <summary>
    /// Reads every row matching one audit, paging past the repository's 10,000-row
    /// window so an aggregate is never a capped sample. The audit's own total from
    /// the envelope decides when the last window was read.
    /// </summary>
    /// <typeparam name="TDto">Entity DTO type served by the repository.</typeparam>
    /// <param name="repository">Read repository.</param>
    /// <param name="filters">Equality filters keyed by DTO property name.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Every matching row, in repository order.</returns>
    private static async Task<IReadOnlyList<TDto>> ReadAllAsync<TDto>(
        IReadRepository<TDto> repository,
        IReadOnlyDictionary<string, string> filters,
        CancellationToken cancellationToken)
        where TDto : class
    {
        var rows = new List<TDto>();
        var offset = 0;
        var total = long.MaxValue;
        while (offset < total)
        {
            var page = await repository.ListAsync(
                new ListQuery(offset, FullScanPageSize, new Dictionary<string, string>(filters)),
                cancellationToken);
            rows.AddRange(page.Items);
            total = page.TotalCount;
            offset += page.Items.Count;
            if (page.Items.Count == 0)
            {
                break;
            }
        }
        return rows;
    }
}
