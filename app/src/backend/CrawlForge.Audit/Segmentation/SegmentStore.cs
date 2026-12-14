using System.Collections.Concurrent;

namespace CrawlForge.Audit.Segmentation;

/// <summary>
/// In-memory segment store (FS-CRAWL-001 §8.7: a saved query applied as a named
/// segment). CRUD is local-only and reversible; the persisted store arrives with
/// the storage layer, and this implementation gives the engine and the wiring
/// workpiece a complete, testable surface.
/// </summary>
/// <remarks>
/// Thread-safe: a concurrent dictionary plus an optional gate. Deterministic:
/// <see cref="ListAsync"/> returns segments ordered by key (ordinal).
/// </remarks>
public sealed class SegmentStore
{
    private readonly ConcurrentDictionary<string, SegmentDefinition> _segments = new(StringComparer.Ordinal);

    /// <summary>Saves (creates or replaces) a segment.</summary>
    /// <param name="segment">Segment definition.</param>
    public void Save(SegmentDefinition segment)
    {
        ArgumentNullException.ThrowIfNull(segment);
        if (string.IsNullOrWhiteSpace(segment.Key))
        {
            throw new ArgumentException("A segment requires a stable key.", nameof(segment));
        }

        _segments[segment.Key] = segment;
    }

    /// <summary>Gets a segment by key.</summary>
    /// <param name="key">Stable segment key.</param>
    /// <returns>The segment; null when absent.</returns>
    public SegmentDefinition? Get(string key) =>
        _segments.TryGetValue(key, out var segment) ? segment : null;

    /// <summary>Deletes a segment; returns true when it existed.</summary>
    /// <param name="key">Stable segment key.</param>
    /// <returns>True when the segment was removed.</returns>
    public bool Delete(string key) => _segments.TryRemove(key, out _);

    /// <summary>Lists all segments ordered by key.</summary>
    /// <returns>Segments ordered by key (ordinal).</returns>
    public IReadOnlyList<SegmentDefinition> List() =>
        _segments.Values.OrderBy(s => s.Key, StringComparer.Ordinal).ToArray();

    /// <summary>Count of stored segments.</summary>
    public int Count => _segments.Count;
}
