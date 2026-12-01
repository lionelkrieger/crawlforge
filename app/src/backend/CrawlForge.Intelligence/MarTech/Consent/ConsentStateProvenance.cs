using System.Text.Json;
using CrawlForge.Contracts.Crawl;

namespace CrawlForge.Intelligence.MarTech.Consent;

/// <summary>
/// One analytics/tag hit read from the stored CDP network waterfall, with its
/// Consent Mode v2 parameters (FS-CRAWL-002 §14.2; WP-11-03, D-028 R12).
/// </summary>
/// <param name="Url">The hit URL.</param>
/// <param name="Gcs">Consent Mode gcs parameter (e.g. G100/G111), when present.</param>
/// <param name="Gcd">Consent Mode gcd parameter, when present.</param>
/// <param name="IsPageView">Whether the hit is an initial-load pageview.</param>
public sealed record ConsentAnalyticsHit(string Url, string? Gcs, string? Gcd, bool IsPageView);

/// <summary>One consent-platform load observed in the waterfall (WP-11-03).</summary>
/// <param name="Vendor">Consent platform classification label.</param>
/// <param name="Url">The load URL.</param>
public sealed record ConsentPlatformLoad(string Vendor, string Url);

/// <summary>
/// Consent network provenance for one rendered state (WP-11-03). Read from the
/// STORED CDP <c>NetworkWaterfall</c> artifact — NOT a proxy capture (D-028 R12,
/// as D1 implemented). Pure URL analysis over the locked
/// <see cref="RenderedNetworkEntry"/> shape; offline, no vendor lookups (E2).
/// </summary>
/// <param name="AnalyticsHits">Analytics/advertising tag hits with gcs/gcd.</param>
/// <param name="ConsentPlatformLoads">Consent-platform loads sequenced by the analyzer.</param>
public sealed record ConsentNetworkProvenance(
    IReadOnlyList<ConsentAnalyticsHit> AnalyticsHits,
    IReadOnlyList<ConsentPlatformLoad> ConsentPlatformLoads)
{
    /// <summary>An empty provenance (no hits observed).</summary>
    public static ConsentNetworkProvenance Empty { get; } = new([], []);

    /// <summary>Distinct gcs values observed across the hits, in first-seen order.</summary>
    public IReadOnlyList<string> GcsValues =>
        AnalyticsHits.Select(h => h.Gcs).Where(g => g is not null).Distinct(StringComparer.Ordinal).Cast<string>().ToList();

    /// <summary>Distinct gcd values observed across the hits, in first-seen order.</summary>
    public IReadOnlyList<string> GcdValues =>
        AnalyticsHits.Select(h => h.Gcd).Where(g => g is not null).Distinct(StringComparer.Ordinal).Cast<string>().ToList();
}

/// <summary>
/// Reads consent provenance from the stored CDP network waterfall (FS-CRAWL-002
/// §14.2; WP-11-03, D-028 R12). Reuses the locked <c>NetworkHitClassifier</c>
/// (gcs/gcd, analytics/pageview markers) and <c>MarTechCatalogue</c> consent
/// signatures — the SAME classifiers the single <c>ConsentModeAnalyzer</c> uses,
/// so per-state provenance is consistent with the finding producer. Also bridges
/// the waterfall onto the analyzer's <see cref="ProxyCapturedRequest"/> input so
/// the engine can run the SINGLE producer per state (no second consent finding
/// producer, D-028 R8).
/// </summary>
public static class ConsentStateProvenanceReader
{
    private static readonly JsonSerializerOptions ArtifactOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>
    /// Reads analytics hits (with gcs/gcd) and consent-platform loads from the
    /// waterfall entries. Non-network/streaming entries are classified by URL the
    /// same way the analyzer classifies proxy captures.
    /// </summary>
    /// <param name="entries">The stored CDP waterfall entries for one state.</param>
    /// <returns>The consent network provenance.</returns>
    public static ConsentNetworkProvenance Read(IReadOnlyList<RenderedNetworkEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var hits = new List<ConsentAnalyticsHit>();
        var loads = new List<ConsentPlatformLoad>();
        var consentSignatures = MarTechCatalogue.Signatures.Where(s => s.Kind == MarTechCatalogue.KindConsent).ToList();

        foreach (var entry in entries)
        {
            if (string.IsNullOrEmpty(entry.Url))
            {
                continue;
            }

            if (NetworkHitClassifier.IsAnalyticsHit(entry.Url))
            {
                hits.Add(new ConsentAnalyticsHit(
                    entry.Url,
                    NetworkHitClassifier.ExtractGcs(entry.Url),
                    NetworkHitClassifier.ExtractGcd(entry.Url),
                    NetworkHitClassifier.IsPageViewHit(entry.Url)));
            }

            foreach (var signature in consentSignatures)
            {
                if (signature.NetworkMarkers.Any(marker => entry.Url.Contains(marker, StringComparison.OrdinalIgnoreCase)))
                {
                    loads.Add(new ConsentPlatformLoad(signature.Vendor, entry.Url));
                    break;
                }
            }
        }

        return new ConsentNetworkProvenance(hits, loads);
    }

    /// <summary>
    /// Deserializes the stored NetworkWaterfall artifact (the canonical camelCase
    /// JSON array written by the capture path). Null/whitespace/malformed → empty
    /// (baseline-preserving; never throws). Accepts the array form the writer emits.
    /// </summary>
    /// <param name="artifactJson">The stored artifact JSON.</param>
    /// <returns>The waterfall entries (empty when absent/malformed).</returns>
    public static IReadOnlyList<RenderedNetworkEntry> DeserializeArtifact(string? artifactJson)
    {
        if (string.IsNullOrWhiteSpace(artifactJson))
        {
            return [];
        }

        try
        {
            var entries = JsonSerializer.Deserialize<List<RenderedNetworkEntry>>(artifactJson, ArtifactOptions);
            return entries ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>Deserializes the artifact and reads its consent provenance in one step.</summary>
    /// <param name="artifactJson">The stored artifact JSON.</param>
    /// <returns>The consent network provenance (empty when absent/malformed).</returns>
    public static ConsentNetworkProvenance ReadArtifact(string? artifactJson) =>
        Read(DeserializeArtifact(artifactJson));

    /// <summary>
    /// Bridges the stored CDP waterfall onto the analyzer's proxy-capture input so
    /// the SINGLE <c>ConsentModeAnalyzer</c> can sequence tag-vs-consent per state
    /// from the rendered provenance (D-028 R12). Capture timestamps come from the
    /// CDP timing <c>wallTime</c> (epoch seconds); absent/unparseable timing yields
    /// <see cref="DateTimeOffset.MinValue"/>, which the analyzer treats conservatively
    /// (never claims a verified before-consent order without a timestamp).
    /// </summary>
    /// <param name="entries">The stored CDP waterfall entries for one state.</param>
    /// <returns>The analyzer-ready captured requests, in waterfall order.</returns>
    public static IReadOnlyList<ProxyCapturedRequest> ToCapturedRequests(IReadOnlyList<RenderedNetworkEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return entries
            .Where(e => !string.IsNullOrEmpty(e.Url))
            .Select(e => new ProxyCapturedRequest(
                e.Url,
                e.Method,
                e.StatusCode,
                e.MimeType,
                ParseWallTime(e.TimingJson)))
            .ToList();
    }

    private static DateTimeOffset ParseWallTime(string? timingJson)
    {
        if (string.IsNullOrWhiteSpace(timingJson))
        {
            return DateTimeOffset.MinValue;
        }

        try
        {
            using var document = JsonDocument.Parse(timingJson);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("wallTime", out var wallTime)
                && wallTime.ValueKind == JsonValueKind.Number
                && wallTime.TryGetDouble(out var seconds))
            {
                return DateTimeOffset.FromUnixTimeMilliseconds((long)(seconds * 1000));
            }
        }
        catch (JsonException)
        {
            // Fall through to the conservative default.
        }

        return DateTimeOffset.MinValue;
    }
}
