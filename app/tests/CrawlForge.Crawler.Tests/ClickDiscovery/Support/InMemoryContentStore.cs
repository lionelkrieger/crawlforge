using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;

namespace CrawlForge.Crawler.Tests.ClickDiscovery;

/// <summary>
/// In-memory <see cref="IContentStore"/> double for click-discovery artifact tests.
/// Implements the real contract (PutAsync / OpenReadAsync / DeleteAsync) and keeps
/// the raw bytes so a test can assert the persisted navigation-inventory shape
/// through the same deserializer the read route uses.
/// </summary>
internal sealed class InMemoryContentStore : IContentStore
{
    private readonly Dictionary<string, byte[]> _artifacts = new(StringComparer.Ordinal);
    private readonly List<ContentArtifactDto> _index = [];
    private long _nextId;

    /// <summary>Index rows in insertion order.</summary>
    public IReadOnlyList<ContentArtifactDto> Index => _index;

    /// <inheritdoc />
    public Task<ContentArtifactDto> PutAsync(long auditId, long urlId, ContentArtifactKind kind, Stream content, CancellationToken cancellationToken = default)
    {
        using var memory = new MemoryStream();
        content.CopyTo(memory);
        var bytes = memory.ToArray();
        var id = Interlocked.Increment(ref _nextId);
        var key = $"mem://{auditId}/{urlId}/{kind}/{id}";
        _artifacts[key] = bytes;
        var row = new ContentArtifactDto(id, auditId, urlId, kind, key, bytes.Length, string.Empty);
        _index.Add(row);
        return Task.FromResult(row);
    }

    /// <inheritdoc />
    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default) =>
        Task.FromResult<Stream?>(_artifacts.TryGetValue(storageKey, out var bytes) ? new MemoryStream(bytes) : null);

    /// <inheritdoc />
    public Task<bool> DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        var removed = _artifacts.Remove(storageKey);
        if (removed)
        {
            _index.RemoveAll(r => r.StorageKey == storageKey);
        }

        return Task.FromResult(removed);
    }

    /// <summary>Raw stored bytes for a key, or null when absent.</summary>
    public byte[]? GetBytes(string storageKey) => _artifacts.TryGetValue(storageKey, out var bytes) ? bytes : null;

    /// <summary>The single index row of a kind, or null when none.</summary>
    public ContentArtifactDto? Single(ContentArtifactKind kind) => _index.SingleOrDefault(r => r.Kind == kind);
}
