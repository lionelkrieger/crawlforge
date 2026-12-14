using System.Text.Json.Nodes;
using CrawlForge.Audit.Segmentation;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;
using Microsoft.AspNetCore.Mvc;

namespace CrawlForge.Api.Controllers;

/// <summary>
/// Saved segments (FS-CRAWL-001 §8.7 "Segments: a saved query applied as a
/// named segment"; CR-017; CAP-H-171). Storage reuses the locked saved_views
/// table under the API-owned surface key <c>segments</c> (WP-12-A4, D-060):
/// the include/exclude rule tree rides <c>filter_json</c> unchanged, display
/// timestamps ride the <see cref="ApiSurfaceMetadataStore"/> sidecar section
/// <c>segments</c>, and member counts are evaluated over the requested audit's
/// stored URL records with the real <see cref="SegmentEvaluator"/>. No schema
/// migration. PUT/DELETE carry the identifier in the body/query string per the
/// frozen route catalog (no {id} segment), exactly like
/// <see cref="QueriesController"/>.
/// </summary>
[Route("api/segments")]
public sealed class SegmentsController : ApiControllerBase
{
    private const string Surface = SegmentWireCatalog.SavedViewSurface;
    private const string MetadataSection = "segments";

    private readonly IReadRepository<SavedViewDto> _reads;
    private readonly IWriteRepository<SavedViewDto> _writes;
    private readonly ApiSurfaceMetadataStore _metadata;
    private readonly SavedViewSegmentStore _store;

    /// <summary>Creates the controller.</summary>
    /// <param name="reads">Saved-view read repository.</param>
    /// <param name="writes">Saved-view write repository.</param>
    /// <param name="settingsReads">Settings read repository (metadata sidecar).</param>
    /// <param name="settingsWrites">Settings write repository (metadata sidecar).</param>
    /// <param name="urls">URL-record read index (audit-scoped member counts).</param>
    public SegmentsController(
        IReadRepository<SavedViewDto> reads,
        IWriteRepository<SavedViewDto> writes,
        IReadRepository<ApplicationSettingsDto> settingsReads,
        IWriteRepository<ApplicationSettingsDto> settingsWrites,
        IReadRepository<UrlRecordDto> urls)
    {
        _reads = reads;
        _writes = writes;
        _metadata = new ApiSurfaceMetadataStore(settingsReads, settingsWrites);
        _store = new SavedViewSegmentStore(reads, writes, urls);
    }

    /// <summary>Lists saved segments with optional name search and audit-scoped member counts.</summary>
    /// <param name="search">Optional name search.</param>
    /// <param name="auditId">Optional audit identifier; when present, <c>count</c> is the member URL count.</param>
    /// <param name="offset">Page offset.</param>
    /// <param name="limit">Page size.</param>
    /// <param name="sort">Optional sort field.</param>
    /// <param name="order">Sort direction.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Paged saved segments.</returns>
    [HttpGet]
    public async Task<ObjectResult> ListAsync(
        [FromQuery] string? search,
        [FromQuery] string? auditId,
        [FromQuery] int offset = 0,
        [FromQuery] int limit = 50,
        [FromQuery] string? sort = null,
        [FromQuery] string? order = null,
        CancellationToken cancellationToken = default)
    {
        if (!TryBindSort(sort, order, ["id", "name"], out var sortBy, out var descending, out var sortError))
        {
            return ValidationError(sortError!);
        }

        var filters = new Dictionary<string, string>(StringComparer.Ordinal) { ["targetSurface"] = Surface };
        var root = await _metadata.LoadAsync(cancellationToken);

        IReadOnlyList<PersistedSegment> segments;
        int total;
        if (string.IsNullOrWhiteSpace(search))
        {
            var page = await _reads.ListAsync(BindListQuery(offset, limit, sortBy, descending, filters), cancellationToken);
            total = (int)page.TotalCount;
            segments = page.Items.Select(SavedViewSegmentStore.ToPersisted).ToList();
        }
        else
        {
            var all = await _reads.ListAsync(new ListQuery(0, 10_000, filters, sortBy, descending), cancellationToken);
            var matched = all.Items.Where(v => v.Name.Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();
            total = matched.Count;
            segments = matched.Skip(offset).Take(Math.Clamp(limit, 1, MaxPageSize)).Select(SavedViewSegmentStore.ToPersisted).ToList();
        }

        Dictionary<string, int>? counts = null;
        if (long.TryParse(auditId, out var audit) && audit > 0)
        {
            counts = (await _store.CountMembersAsync(audit, cancellationToken)).ToDictionary(
                pair => pair.Key,
                pair => pair.Value,
                StringComparer.Ordinal);
        }

        var items = segments.Select(segment => ToWire(segment, root, counts)).ToList();
        return OkEnvelope(items, new PaginationMetadata(offset, limit, total));
    }

    /// <summary>Creates a saved segment.</summary>
    /// <param name="request">Name, rule tree and optional originating saved query.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Created segment.</returns>
    [HttpPost]
    public async Task<ObjectResult> CreateAsync([FromBody] SegmentCreateRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return ValidationError("A segment name is required.", [new ApiFieldError("name", "Provide a name.")]);
        }

        var savedQueryId = NormalizeSavedQueryId(request.SavedQueryId);
        long savedQueryRowId = 0;
        if (savedQueryId is not null && !long.TryParse(savedQueryId, out savedQueryRowId))
        {
            return ValidationError(
                "The saved-query identifier must be numeric.",
                [new ApiFieldError("savedQueryId", "Provide a valid saved query identifier.")]);
        }

        if (savedQueryId is not null)
        {
            var query = await _reads.GetByIdAsync(savedQueryRowId, cancellationToken);
            if (query is null || query.TargetSurface != SegmentWireCatalog.SavedQuerySurface)
            {
                return ValidationError(
                    "The saved query does not exist.",
                    [new ApiFieldError("savedQueryId", "Provide an existing saved query identifier.")]);
            }
        }

        if (request.RuleTree is null)
        {
            return ValidationError(
                "A segment requires a rule tree.",
                [new ApiFieldError("ruleTree", "Provide an include/exclude rule tree.")]);
        }

        var diagnostics = ValidateRuleTree(request.RuleTree);
        if (diagnostics.Count > 0)
        {
            return ValidationError(diagnostics[0], [new ApiFieldError("ruleTree", string.Join(" ", diagnostics))]);
        }

        var definition = ToDefinition("0", request.Name.Trim(), request.RuleTree);
        var created = await _store.CreateAsync(definition, savedQueryId, cancellationToken);

        var root = await _metadata.LoadAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        ApiSurfaceMetadataStore.WriteEntry(root, MetadataSection, created.Id.ToString(), new ApiSurfaceMetadataStore.Entry(null, now, now));
        await _metadata.SaveAsync(root, cancellationToken);

        return CreatedEnvelope(ToWire(created, root));
    }

    /// <summary>Updates a saved segment (identifier in body; null members preserve the stored value).</summary>
    /// <param name="request">Identifier and fields to update.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Updated segment.</returns>
    [HttpPut]
    public async Task<ObjectResult> UpdateAsync([FromBody] SegmentUpdateRequest request, CancellationToken cancellationToken)
    {
        if (!long.TryParse(request.Id, out var id))
        {
            return ValidationError("A segment identifier is required.", [new ApiFieldError("id", "Provide the segment identifier.")]);
        }

        var existing = await _store.GetAsync(id, cancellationToken);
        if (existing is null)
        {
            return NotFoundError($"Segment {request.Id} does not exist.");
        }

        var name = request.Name is null ? existing.Definition.Name : request.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return ValidationError("A segment name is required.", [new ApiFieldError("name", "Provide a name.")]);
        }

        var include = existing.Definition.Include;
        var exclude = existing.Definition.Exclude;
        if (request.RuleTree is not null)
        {
            var diagnostics = ValidateRuleTree(request.RuleTree);
            if (diagnostics.Count > 0)
            {
                return ValidationError(diagnostics[0], [new ApiFieldError("ruleTree", string.Join(" ", diagnostics))]);
            }

            var replacement = ToDefinition(id.ToString(), name, request.RuleTree);
            include = replacement.Include;
            exclude = replacement.Exclude;
        }

        var savedQueryId = request.SavedQueryId is null ? existing.SavedQueryId : NormalizeSavedQueryId(request.SavedQueryId);
        long savedQueryRowId = 0;
        if (savedQueryId is not null && !long.TryParse(savedQueryId, out savedQueryRowId))
        {
            return ValidationError(
                "The saved-query identifier must be numeric.",
                [new ApiFieldError("savedQueryId", "Provide a valid saved query identifier.")]);
        }

        if (savedQueryId is not null)
        {
            var query = await _reads.GetByIdAsync(savedQueryRowId, cancellationToken);
            if (query is null || query.TargetSurface != SegmentWireCatalog.SavedQuerySurface)
            {
                return ValidationError(
                    "The saved query does not exist.",
                    [new ApiFieldError("savedQueryId", "Provide an existing saved query identifier.")]);
            }
        }

        var updated = await _store.UpdateAsync(
            id,
            new SegmentDefinition(id.ToString(), name, include, exclude),
            savedQueryId,
            cancellationToken);

        var root = await _metadata.LoadAsync(cancellationToken);
        var entry = ApiSurfaceMetadataStore.ReadEntry(root, MetadataSection, id.ToString());
        var now = DateTimeOffset.UtcNow;
        ApiSurfaceMetadataStore.WriteEntry(root, MetadataSection, id.ToString(), new ApiSurfaceMetadataStore.Entry(null, entry?.CreatedAt ?? now, now));
        await _metadata.SaveAsync(root, cancellationToken);

        return OkEnvelope(ToWire(updated, root));
    }

    /// <summary>Deletes a saved segment (identifier in query string).</summary>
    /// <param name="id">Segment identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Deletion confirmation.</returns>
    [HttpDelete]
    public async Task<ObjectResult> DeleteAsync([FromQuery] string? id, CancellationToken cancellationToken)
    {
        if (!long.TryParse(id, out var parsedId))
        {
            return ValidationError("A segment identifier is required.", [new ApiFieldError("id", "Provide the segment identifier.")]);
        }

        if (await _store.GetAsync(parsedId, cancellationToken) is null)
        {
            return NotFoundError($"Segment {id} does not exist.");
        }

        await _store.DeleteAsync(parsedId, cancellationToken);
        var root = await _metadata.LoadAsync(cancellationToken);
        ApiSurfaceMetadataStore.RemoveEntry(root, MetadataSection, parsedId.ToString());
        await _metadata.SaveAsync(root, cancellationToken);
        return OkEnvelope(new DeletionConfirmationWire(parsedId.ToString(), true));
    }

    private static string? NormalizeSavedQueryId(string? savedQueryId) =>
        string.IsNullOrWhiteSpace(savedQueryId) ? null : savedQueryId.Trim();

    private static IReadOnlyList<string> ValidateRuleTree(SegmentRuleTreeWire tree)
    {
        var diagnostics = new List<string>();
        diagnostics.AddRange(ValidateRules(tree.Include));
        diagnostics.AddRange(ValidateRules(tree.Exclude));
        return diagnostics;
    }

    private static IReadOnlyList<string> ValidateRules(IReadOnlyList<SegmentRuleWire>? rules)
    {
        var diagnostics = new List<string>();
        if (rules is null)
        {
            return diagnostics;
        }

        foreach (var rule in rules)
        {
            if (!EnumWireNames.TryParse<SegmentRuleKind>(rule.Kind, out var kind))
            {
                diagnostics.Add($"Unknown segment rule kind '{rule.Kind}'.");
                continue;
            }

            diagnostics.AddRange(SegmentEvaluator.ValidateRule(
                new SegmentRule(kind, rule.Value ?? string.Empty, rule.Negate, rule.CaseSensitive)));
        }

        return diagnostics;
    }

    private static SegmentDefinition ToDefinition(string key, string name, SegmentRuleTreeWire tree) =>
        new(
            key,
            name,
            (tree.Include ?? []).Select(ToEngineRule).ToList(),
            (tree.Exclude ?? []).Select(ToEngineRule).ToList());

    private static SegmentRule ToEngineRule(SegmentRuleWire rule) =>
        new(
            EnumWireNames.TryParse<SegmentRuleKind>(rule.Kind, out var kind) ? kind : SegmentRuleKind.PathPattern,
            rule.Value ?? string.Empty,
            rule.Negate,
            rule.CaseSensitive);

    private static SegmentWire ToWire(PersistedSegment segment, JsonObject root, IReadOnlyDictionary<string, int>? counts = null)
    {
        var entry = ApiSurfaceMetadataStore.ReadEntry(root, MetadataSection, segment.Id.ToString());
        var fallback = DateTimeOffset.UnixEpoch;
        var count = counts is not null && counts.TryGetValue(segment.Definition.Key, out var matched) ? matched : 0;

        return new SegmentWire(
            segment.Id.ToString(),
            segment.Definition.Name,
            segment.SavedQueryId is null ? SegmentWireCatalog.SourceKindRules : SegmentWireCatalog.SourceKindSavedQuery,
            new SegmentRuleTreeWire(
                segment.Definition.Include.Select(ToRuleWire).ToList(),
                segment.Definition.Exclude.Select(ToRuleWire).ToList()),
            segment.SavedQueryId,
            count,
            entry?.CreatedAt ?? fallback,
            entry?.UpdatedAt ?? fallback);
    }

    private static SegmentRuleWire ToRuleWire(SegmentRule rule) =>
        new(EnumWireNames.ToWireValue(rule.Kind), rule.Value, rule.Negate, rule.CaseSensitive);
}
