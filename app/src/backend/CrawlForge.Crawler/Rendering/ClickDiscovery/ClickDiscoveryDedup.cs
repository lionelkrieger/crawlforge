namespace CrawlForge.Crawler.Rendering.ClickDiscovery;

/// <summary>
/// Per-audit DOM-signature deduplication (§5.6.4 bounds): repeated components
/// (for example the same menu on every page) are triggered once per audit. The
/// engine call site (WP-11-05) creates ONE instance per audit and passes it into
/// every page's click-discovery invocation; the set lives for the audit.
/// Thread-safe: renders may run concurrently.
/// </summary>
public sealed class ClickDiscoveryDedup
{
    private readonly HashSet<string> _signatures = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    /// <summary>Whether a control signature has already been triggered this audit.</summary>
    /// <param name="signature">The control's DOM signature.</param>
    /// <returns>True when already seen.</returns>
    public bool Contains(string signature)
    {
        lock (_gate)
        {
            return _signatures.Contains(signature);
        }
    }

    /// <summary>Records a control signature as triggered this audit.</summary>
    /// <param name="signature">The control's DOM signature.</param>
    /// <returns>True when newly added; false when already present.</returns>
    public bool Add(string signature)
    {
        lock (_gate)
        {
            return _signatures.Add(signature);
        }
    }

    /// <summary>Number of distinct control signatures triggered this audit.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _signatures.Count;
            }
        }
    }
}
