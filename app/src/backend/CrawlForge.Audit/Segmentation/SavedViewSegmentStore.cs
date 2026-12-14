using System.Globalization;
using System.Text.Json;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;

namespace CrawlForge.Audit.Segmentation;

/// <summary>
/// One persisted segment row mapped onto its engine definition. The row lives
/// in the locked <c>saved_views</c> table under the <c>segments</c> surface key
/// (WP-12-A4, D-060); <see cref="SegmentDefinition.Key"/> is the row identifier.
/// </summary>
/// <param name="Id">saved_views row identifier.</param>
/// <param name="Definition">Engine segment definition (include OR, exclude wins).</param>
/// <param name="SavedQueryId">Originating saved-query identifier, when any.</param>
public sealed record PersistedSegment(long Id, SegmentDefinition Definition, string? SavedQueryId);

/// <summary>
/// Saved-view-backed segment store (FS-CRAWL-001 §8.7; WP-12-A4, D-060). Binds
/// the segmentation engine to persisted definitions: segments are
/// <c>saved_views</c> rows under the API-owned surface key <c>segments</c>, the
/// include/exclude rule tree rides <c>filter_json</c> unchanged, and member
/// counts are evaluated over an audit's stored URL records with the real
/// <see cref="SegmentEvaluator"/> (no network, no page bodies).
/// </summary>
/// <remarks>
/// Additive-only: the in-memory <see cref="SegmentStore"/> stays the unit-test
/// surface; this store is the persisted counterpart the API and the wiring
/// workpiece use. Deterministic: rows are ordered by id.
/// </remarks>
public sealed class SavedViewSegmentStore
{
    private const int PageSize = 500;
    private const int MaxRows = 10_000;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IReadRepository<SavedViewDto> _reads;
    private readonly IWriteRepository<SavedViewDto> _writes;
    private readonly IReadRepository<UrlRecordDto> _urls;
    private readonly SegmentEvaluator _evaluator;
    private readonly SegmentOptions _options;

    /// <summary>Creates the persisted store.</summary>
    /// <param name="reads">Saved-view read repository.</param>
    /// <param name="writes">Saved-view write repository.</param>
    /// <param name="urls">URL-record read index (audit-scoped candidate loading).</param>
    /// <param name="evaluator">Segment evaluator; null builds a default one.</param>
    /// <param name="options">Evaluation bounds.</param>
    public SavedViewSegmentStore(
        IReadRepository<SavedViewDto> reads,
        IWriteRepository<SavedViewDto> writes,
        IReadRepository<UrlRecordDto> urls,
        SegmentEvaluator? evaluator = null,
        SegmentOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(reads);
        ArgumentNullException.ThrowIfNull(writes);
        ArgumentNullException.ThrowIfNull(urls);

        _reads = reads;
        _writes = writes;
        _urls = urls;
        _evaluator = evaluator ?? new SegmentEvaluator();
        _options = options ?? SegmentOptions.Default;
    }

    /// <summary>Lists every persisted segment ordered by identifier.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Persisted segments ordered by id.</returns>
    public async Task<IReadOnlyList<PersistedSegment>> ListAsync(CancellationToken cancellationToken = default)
    {
        var page = await _reads.ListAsync(
            new ListQuery(0, MaxRows, Filters(), "id"),
            cancellationToken).ConfigureAwait(false);

        return page.Items.Select(ToPersisted).ToList();
    }

    /// <summary>Gets one persisted segment by row identifier.</summary>
    /// <param name="id">saved_views row identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The segment, or null when absent or not a segment row.</returns>
    public async Task<PersistedSegment?> GetAsync(long id, CancellationToken cancellationToken = default)
    {
        var view = await _reads.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return view is { TargetSurface: SegmentWireCatalog.SavedViewSurface } ? ToPersisted(view) : null;
    }

    /// <summary>Creates a persisted segment row.</summary>
    /// <param name="definition">Segment definition (the key is replaced by the row id).</param>
    /// <param name="savedQueryId">Optional originating saved-query identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The created segment.</returns>
    public async Task<PersistedSegment> CreateAsync(
        SegmentDefinition definition,
        string? savedQueryId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var created = await _writes.CreateAsync(
            new SavedViewDto(0, definition.Name, SegmentWireCatalog.SavedViewSurface, Serialize(definition, savedQueryId)),
            cancellationToken).ConfigureAwait(false);

        return new PersistedSegment(created.Id, WithKey(definition, created.Id), savedQueryId);
    }

    /// <summary>Updates a persisted segment row.</summary>
    /// <param name="id">saved_views row identifier.</param>
    /// <param name="definition">Replacement definition.</param>
    /// <param name="savedQueryId">Originating saved-query identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The updated segment.</returns>
    public async Task<PersistedSegment> UpdateAsync(
        long id,
        SegmentDefinition definition,
        string? savedQueryId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var updated = await _writes.UpdateAsync(
            new SavedViewDto(id, definition.Name, SegmentWireCatalog.SavedViewSurface, Serialize(definition, savedQueryId)),
            cancellationToken).ConfigureAwait(false);

        return new PersistedSegment(updated.Id, WithKey(definition, updated.Id), savedQueryId);
    }

    /// <summary>Deletes a persisted segment row; returns true when it existed.</summary>
    /// <param name="id">saved_views row identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True when the row was deleted.</returns>
    public async Task<bool> DeleteAsync(long id, CancellationToken cancellationToken = default) =>
        await _writes.DeleteAsync(id, cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Evaluates every persisted segment over one audit's stored URL records
    /// and returns the member URL count per segment key (§8.7 dashboard
    /// counts). The segment definition is global; the count is audit-scoped.
    /// </summary>
    /// <param name="auditId">Audit identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Member URL count keyed by segment key (the row identifier).</returns>
    public async Task<IReadOnlyDictionary<string, int>> CountMembersAsync(
        long auditId,
        CancellationToken cancellationToken = default)
    {
        var segments = await ListAsync(cancellationToken).ConfigureAwait(false);
        var candidates = await LoadCandidatesAsync(auditId, cancellationToken).ConfigureAwait(false);

        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var segment in segments)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var matches = _evaluator.Evaluate(segment.Definition, candidates, _options);
            var aggregate = SegmentEvaluator.Aggregate(segment.Definition, matches);
            counts[segment.Definition.Key] = aggregate.MatchedUrlCount;
        }

        return counts;
    }

    /// <summary>Maps a saved_views row onto a persisted segment (the surface key is the caller's filter).</summary>
    /// <param name="view">Saved-view row.</param>
    /// <returns>The persisted segment; the key is the row identifier.</returns>
    public static PersistedSegment ToPersisted(SavedViewDto view)
    {
        ArgumentNullException.ThrowIfNull(view);

        var document = Parse(view.FilterJson);
        return new PersistedSegment(
            view.Id,
            WithKey(new SegmentDefinition(view.Id.ToString(CultureInfo.InvariantCulture), view.Name, document.Include, document.Exclude), view.Id),
            document.SavedQueryId);
    }

    private static SegmentDefinition WithKey(SegmentDefinition definition, long id) =>
        definition with { Key = id.ToString(CultureInfo.InvariantCulture) };

    private static IReadOnlyDictionary<string, string> Filters() =>
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["targetSurface"] = SegmentWireCatalog.SavedViewSurface,
        };

    private static string Serialize(SegmentDefinition definition, string? savedQueryId)
    {
        object payload = new
        {
            savedQueryId,
            include = definition.Include.Select(SerializeRule),
            exclude = definition.Exclude.Select(SerializeRule),
        };

        return JsonSerializer.Serialize(payload, JsonOptions);
    }

    private static object SerializeRule(SegmentRule rule) => new
    {
        kind = EnumWireNames.ToWireValue(rule.Kind),
        value = rule.Value,
        negate = rule.Negate,
        caseSensitive = rule.CaseSensitive,
    };

    private static SegmentDocument Parse(string filterJson)
    {
        if (string.IsNullOrWhiteSpace(filterJson))
        {
            return new SegmentDocument(null, [], []);
        }

        using var document = JsonDocument.Parse(filterJson);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return new SegmentDocument(null, [], []);
        }

        var savedQueryId = root.TryGetProperty("savedQueryId", out var savedQueryElement)
            && savedQueryElement.ValueKind == JsonValueKind.String
                ? savedQueryElement.GetString()
                : null;

        return new SegmentDocument(savedQueryId, ParseRules(root, "include"), ParseRules(root, "exclude"));
    }

    private static List<SegmentRule> ParseRules(JsonElement root, string name)
    {
        var rules = new List<SegmentRule>();
        if (!root.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.Array)
        {
            return rules;
        }

        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var kind = item.TryGetProperty("kind", out var kindElement)
                && EnumWireNames.TryParse<SegmentRuleKind>(kindElement.GetString(), out var parsed)
                    ? parsed
                    : SegmentRuleKind.PathPattern;
            var value = item.TryGetProperty("value", out var valueElement) ? valueElement.GetString() ?? string.Empty : string.Empty;
            var negate = item.TryGetProperty("negate", out var negateElement) && negateElement.ValueKind == JsonValueKind.True;
            var caseSensitive = item.TryGetProperty("caseSensitive", out var caseElement) && caseElement.ValueKind == JsonValueKind.True;

            rules.Add(new SegmentRule(kind, value, negate, caseSensitive));
        }

        return rules;
    }

    private async Task<IReadOnlyList<SegmentCandidate>> LoadCandidatesAsync(long auditId, CancellationToken cancellationToken)
    {
        var result = new List<SegmentCandidate>();
        var offset = 0;
        while (result.Count < _options.MaxEvaluatedUrls)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = await _urls.ListAsync(new ListQuery(
                Offset: offset,
                Limit: PageSize,
                Filters: new Dictionary<string, string>
                {
                    ["auditId"] = auditId.ToString(CultureInfo.InvariantCulture),
                },
                SortBy: "id"), cancellationToken).ConfigureAwait(false);
            if (page.Items.Count == 0)
            {
                break;
            }

            foreach (var record in page.Items)
            {
                if (result.Count >= _options.MaxEvaluatedUrls)
                {
                    break;
                }

                result.Add(SegmentCandidateFactory.FromUrlRecord(record));
            }

            offset += page.Items.Count;
            if (offset >= page.TotalCount)
            {
                break;
            }
        }

        return result;
    }

    /// <summary>The persisted filter_json document of one segment.</summary>
    /// <param name="SavedQueryId">Originating saved-query identifier.</param>
    /// <param name="Include">Include clauses.</param>
    /// <param name="Exclude">Exclude clauses.</param>
    private sealed record SegmentDocument(
        string? SavedQueryId,
        IReadOnlyList<SegmentRule> Include,
        IReadOnlyList<SegmentRule> Exclude);
}
