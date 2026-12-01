using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;

namespace CrawlForge.Crawler.Tests.ClickDiscovery;

/// <summary>
/// In-memory content-store double for click-discovery artifact proofs. Captures
/// the exact bytes written per (audit, url, kind) so a test can feed them back
/// through the REAL read-route deserializer (shape parity, §12.2).
/// </summary>
internal sealed class InMemoryContentStore : IContentStore
{
    private readonly Dictionary<string, byte[]> _blobs = new(StringComparer.Ordinal);
    private readonly List<ContentArtifactDto> _index = [];
    private long _nextId;

    public IReadOnlyList<ContentArtifactDto> Index => _index;

    public byte[]? GetBytes(string storageKey) => _blobs.TryGetValue(storageKey, out var bytes) ? bytes : null;

    public ContentArtifactDto? Single(ContentArtifactKind kind) =>
        _index.SingleOrDefault(a => a.Kind == kind);

    public Task<ContentArtifactDto> PutAsync(long auditId, long urlId, ContentArtifactKind kind, Stream content, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        content.CopyTo(buffer);
        var bytes = buffer.ToArray();
        var storageKey = $"{auditId}:{urlId}:{kind}:{Interlocked.Increment(ref _nextId)}";
        _blobs[storageKey] = bytes;
        var row = new ContentArtifactDto(_nextId, auditId, urlId, kind, storageKey, bytes.Length, "hash-" + _nextId);
        _index.Add(row);
        return Task.FromResult(row);
    }

    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default) =>
        Task.FromResult<Stream?>(_blobs.TryGetValue(storageKey, out var bytes) ? new MemoryStream(bytes) : null);

    public Task<bool> DeleteAsync(string storageKey, CancellationToken cancellationToken = default) =>
        Task.FromResult(_blobs.Remove(storageKey));
}
