using System.Text.Json;
using CrawlForge.Contracts.Constants;

namespace CrawlForge.Intelligence.MarTech.Consent;

/// <summary>
/// Custom consent selectors for one platform (FS-CRAWL-002 §14.2.1; WP-11-03).
/// Mirrors the locked <c>consentStates</c> carrier's platform-selector entry
/// (WP-11-A2, D-029). A custom selector overrides the built-in catalog for the
/// named platform; null selectors fall back to the built-in (or none).
/// </summary>
/// <param name="Platform">Platform identifier (for example "Cookiebot" or a custom name).</param>
/// <param name="AcceptSelector">CSS selector that accepts consent; null = built-in/none.</param>
/// <param name="RejectSelector">CSS selector that rejects consent; null = built-in/none.</param>
public sealed record ConsentPlatformSelector(string Platform, string? AcceptSelector, string? RejectSelector);

/// <summary>
/// Parsed consent-state definitions (FS-CRAWL-002 §14.2.1; WP-11-03, D-029). The
/// Intelligence-side view of the LOCKED <c>consent_states_json</c> carrier
/// (WP-11-A2) on the configuration/project snapshot — parsed locally exactly as
/// <see cref="MarTechOptions"/> parses <c>beacon_patterns_json</c>, so this layer
/// never depends on the API wire records. Selects one or more consent states
/// (none/accepted/rejected), optional custom platform selectors, and the
/// multi-state sampling behaviour. Absent/malformed carrier → null (the planner
/// then defaults to the no-interaction render, §14.2.1 content-analysis baseline).
/// </summary>
/// <param name="States">Selected consent-state tokens (<see cref="ConsentStateTokens"/>), none first.</param>
/// <param name="PlatformSelectors">Custom platform selectors; empty = built-in selectors only.</param>
/// <param name="SampleSize">Multi-state sampling cap in URLs (§14.2.1 about 20 by default); null = default.</param>
/// <param name="SampleEveryUrl">True renders every URL in all selected states; false = sample.</param>
public sealed record ConsentStateDefinitions(
    IReadOnlyList<string> States,
    IReadOnlyList<ConsentPlatformSelector> PlatformSelectors,
    int? SampleSize,
    bool SampleEveryUrl)
{
    private static readonly JsonSerializerOptions ParseOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>
    /// Parses the stored <c>consent_states_json</c> document (camelCase). Null or
    /// whitespace → null (absent). Malformed JSON → null (baseline-preserving,
    /// never throws). State tokens are filtered to the locked vocabulary and
    /// de-duplicated; the no-interaction state is always retained for content
    /// analysis (§14.2.1). A positive sampling cap is honored; non-positive → null.
    /// </summary>
    /// <param name="consentStatesJson">The stored carrier document, when present.</param>
    /// <returns>The parsed definitions, or null when absent/malformed.</returns>
    public static ConsentStateDefinitions? Parse(string? consentStatesJson)
    {
        if (string.IsNullOrWhiteSpace(consentStatesJson))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(consentStatesJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var root = document.RootElement;
            var states = ReadStates(root);
            var selectors = ReadSelectors(root);
            int? sampleSize = root.TryGetProperty("sampleSize", out var sample)
                && sample.ValueKind == JsonValueKind.Number
                && sample.TryGetInt32(out var size)
                && size >= 1
                    ? size
                    : null;
            var everyUrl = root.TryGetProperty("sampleEveryUrl", out var every)
                && every.ValueKind == JsonValueKind.True;

            return new ConsentStateDefinitions(states, selectors, sampleSize, everyUrl);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IReadOnlyList<string> ReadStates(JsonElement root)
    {
        var ordered = new List<string>();
        if (root.TryGetProperty("states", out var states) && states.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in states.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                var token = item.GetString();
                if (token is not null
                    && ConsentStateTokens.All.Contains(token, StringComparer.Ordinal)
                    && !ordered.Contains(token, StringComparer.Ordinal))
                {
                    ordered.Add(token);
                }
            }
        }

        // §14.2.1: content analysis uses the no-interaction render. Always keep
        // none, and put it first so the baseline crawler view is captured first.
        if (!ordered.Contains(ConsentStateTokens.None, StringComparer.Ordinal))
        {
            ordered.Insert(0, ConsentStateTokens.None);
        }
        else
        {
            ordered.Remove(ConsentStateTokens.None);
            ordered.Insert(0, ConsentStateTokens.None);
        }

        return ordered;
    }

    private static IReadOnlyList<ConsentPlatformSelector> ReadSelectors(JsonElement root)
    {
        if (!root.TryGetProperty("platformSelectors", out var selectors) || selectors.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var result = new List<ConsentPlatformSelector>();
        foreach (var item in selectors.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var platform = item.TryGetProperty("platform", out var p) && p.ValueKind == JsonValueKind.String
                ? p.GetString()
                : null;
            if (string.IsNullOrWhiteSpace(platform))
            {
                continue;
            }

            var accept = item.TryGetProperty("acceptSelector", out var a) && a.ValueKind == JsonValueKind.String
                ? a.GetString()
                : null;
            var reject = item.TryGetProperty("rejectSelector", out var r) && r.ValueKind == JsonValueKind.String
                ? r.GetString()
                : null;
            result.Add(new ConsentPlatformSelector(platform, accept, reject));
        }

        return result;
    }
}
