using System.Text.Json;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.Security;

/// <summary>
/// One WAF detection as bound by the specialist surface (UI-16): provider,
/// challenge class, confidence and the matched evidence facets. View binding
/// only — the detection engine and the per-URL persistence were fixed in
/// WP-09-02; this shape is what the specialist view renders.
/// </summary>
/// <param name="UrlId">URL record that produced the detection.</param>
/// <param name="CanonicalUrl">Canonical URL of that record, when supplied.</param>
/// <param name="Provider">Provider wire value (locked enum vocabulary).</param>
/// <param name="ChallengeClass">Challenge-class wire value.</param>
/// <param name="Confidence">Detection confidence in [0,1].</param>
/// <param name="Facets">Distinct matched evidence facets (header, cookie, body,
/// title, dom-marker, script), ordered.</param>
/// <param name="SignatureKey">Matched catalogue signature key, when any.</param>
/// <param name="ResolvedByRendering">Whether rendering resolved the challenge.</param>
/// <param name="DetectedAt">Detection timestamp (UTC).</param>
/// <param name="EvidenceJson">Raw structured evidence payload.</param>
public sealed record WafSpecialistDetection(
    long UrlId,
    string? CanonicalUrl,
    string Provider,
    string ChallengeClass,
    double Confidence,
    IReadOnlyList<string> Facets,
    string? SignatureKey,
    bool ResolvedByRendering,
    DateTimeOffset DetectedAt,
    string EvidenceJson);

/// <summary>
/// Aggregate view model over a set of WAF detections: the rows plus the
/// provider/class breakdown the specialist surface charts.
/// </summary>
public sealed record WafSpecialistSummary(
    IReadOnlyList<WafSpecialistDetection> Detections,
    int Total,
    IReadOnlyDictionary<string, int> ByProvider,
    IReadOnlyDictionary<string, int> ByChallengeClass,
    int ResolvedByRendering);

/// <summary>
/// Binds the WP-09-02 WAF detection records onto the specialist surface data
/// (detections with provider, confidence, facets). Pure and offline: a function
/// of the persisted <see cref="WafDetectionDto"/> rows and the URL map. The
/// detection engine is NOT rebuilt here — this is the view-binding seam for the
/// UI-16 specialist surface (component WP-12-08, mount WP-12-18).
/// </summary>
public static class WafSpecialistSurface
{
    /// <summary>
    /// Builds the specialist rows and aggregate from persisted detections.
    /// </summary>
    /// <param name="detections">Persisted WAF detections for one audit.</param>
    /// <param name="canonicalUrlByUrlId">Optional URL map (url id → canonical URL).</param>
    /// <returns>The specialist summary.</returns>
    public static WafSpecialistSummary Build(
        IReadOnlyList<WafDetectionDto> detections,
        IReadOnlyDictionary<long, string>? canonicalUrlByUrlId = null)
    {
        ArgumentNullException.ThrowIfNull(detections);

        var rows = new List<WafSpecialistDetection>(detections.Count);
        var byProvider = new Dictionary<string, int>(StringComparer.Ordinal);
        var byClass = new Dictionary<string, int>(StringComparer.Ordinal);
        var resolved = 0;

        foreach (var detection in detections)
        {
            var provider = EnumWireNames.ToWireValue(detection.Provider);
            var challengeClass = EnumWireNames.ToWireValue(detection.ChallengeClass);
            var (confidence, facets) = ParseEvidence(detection.EvidenceJson);

            byProvider[provider] = byProvider.GetValueOrDefault(provider) + 1;
            byClass[challengeClass] = byClass.GetValueOrDefault(challengeClass) + 1;

            if (detection.ResolvedByRendering)
            {
                resolved++;
            }

            string? canonicalUrl = null;
            if (canonicalUrlByUrlId is not null)
            {
                canonicalUrlByUrlId.TryGetValue(detection.UrlId, out canonicalUrl);
            }

            rows.Add(new WafSpecialistDetection(
                detection.UrlId,
                canonicalUrl,
                provider,
                challengeClass,
                confidence,
                facets,
                detection.SignatureKey,
                detection.ResolvedByRendering,
                detection.DetectedAt,
                detection.EvidenceJson));
        }

        return new WafSpecialistSummary(
            rows.OrderByDescending(r => r.Confidence).ThenBy(r => r.UrlId).ToArray(),
            rows.Count,
            byProvider,
            byClass,
            resolved);
    }

    private static (double Confidence, IReadOnlyList<string> Facets) ParseEvidence(string evidenceJson)
    {
        if (string.IsNullOrWhiteSpace(evidenceJson))
        {
            return (1.0, []);
        }

        try
        {
            using var document = JsonDocument.Parse(evidenceJson);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return (1.0, []);
            }

            var confidence = 1.0;
            if (root.TryGetProperty("confidence", out var confidenceElement)
                && confidenceElement.ValueKind is JsonValueKind.Number)
            {
                confidence = confidenceElement.GetDouble();
            }

            var facets = new List<string>();
            if (root.TryGetProperty("matchedFacets", out var facetsElement)
                && facetsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var facet in facetsElement.EnumerateArray())
                {
                    var value = facet.GetString();
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        facets.Add(value);
                    }
                }
            }

            return (confidence, facets.Distinct(StringComparer.Ordinal).OrderBy(f => f, StringComparer.Ordinal).ToArray());
        }
        catch (JsonException)
        {
            return (1.0, []);
        }
    }
}
