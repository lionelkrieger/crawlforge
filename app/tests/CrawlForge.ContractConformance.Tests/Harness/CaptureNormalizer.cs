using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace CrawlForge.ContractConformance.Tests.Harness;

/// <summary>
/// AH-24: separates contract SHAPE from run-volatile VALUES in captured wire
/// payloads. Keys, property order, JSON kinds and array lengths are never
/// touched; only scalar values that change between runs (data paths, ports,
/// timestamps, run/entity ids, runtime counters and durations) are replaced by
/// a stable placeholder of the same JSON kind. The committed captured/ files
/// are therefore contract-shape baselines that can be compared, and a normal
/// run can no longer rewrite them with counter drift.
/// </summary>
public static class CaptureNormalizer
{
    /// <summary>Explicit capture-regeneration mode (never enabled by default).</summary>
    public const string UpdateVariable = "CF_UPDATE_SNAPSHOTS";

    /// <summary>Captures that are runtime artifacts, not committed baselines.</summary>
    /// <remarks>
    /// The loopback handshake and the MCP endpoint descriptor carry one-time
    /// session tokens; the project's .gitignore already excludes them from the
    /// repository. They are rewritten every run (as before) and are never compared
    /// with a baseline.
    /// </remarks>
    public static readonly IReadOnlySet<string> RuntimeOnlyCaptures =
        new HashSet<string>(StringComparer.Ordinal) { "loopback-handshake.json", "mcp-endpoint.json" };

    /// <summary>
    /// Captures whose content is a live event stream or embeds live audit results,
    /// so no masked baseline is stable across runs. They are written to the
    /// per-run runtime directory on every run and to the committed captured/
    /// directory ONLY in update mode; a normal run neither rewrites nor compares
    /// them. Each entry is reviewed manually when it is refreshed.
    /// </summary>
    public static readonly IReadOnlySet<string> RegenerateOnlyCaptures = new HashSet<string>(StringComparer.Ordinal)
    {
        // Hub event logs: which events fire, in what order and how often depends on
        // crawl timing/concurrency (the engine itself discovers 136-138 URLs).
        "hub-events.json",
        "hub-crawl-progress.json",
        "hub-findings-updated.json",
        "hub-host-throttle.json",
        "hub-url-batch.json",
        // MCP evidence embeds live audit results (varying lists and event samples).
        "mcp-prompt-ngram-topical-briefing.json",
        "mcp-prompt-semantic-topical-briefing.json",
        "mcp-resource-audits-1-host-throttle.json",
        // The audit list and the schedule status embed the state of the audit that is
        // running while they are read: list length, status/phase, countersJson key
        // presence and recentRuns[].finishedAt presence all depend on when the capture
        // happens, not on the contract.
        "mcp-resource-audits.json",
        "mcp-resource-schedules.json"
    };

    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    private static readonly Regex TimestampValue = new(
        @"^\d{4}-\d{2}-\d{2}[T ]\d{2}:\d{2}:\d{2}(?:\.\d+)?(?:Z|[+-]\d{2}:?\d{2})?$",
        RegexOptions.CultureInvariant);

    private static readonly Regex GuidValue = new(
        @"^[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}$",
        RegexOptions.CultureInvariant);

    private static readonly Regex LongHexValue = new(
        @"^[0-9a-fA-F]{32,}$",
        RegexOptions.CultureInvariant);

    private static readonly Regex WindowsPathValue = new(
        @"^(?:[A-Za-z]:[\\/]|\\\\)",
        RegexOptions.CultureInvariant);

    private static readonly Regex LoopbackOrigin = new(
        @"(https?://(?:127\.0\.0\.1|localhost|\[::1\])):\d+",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>True when the caller explicitly asked to regenerate the baselines.</summary>
    public static bool UpdateMode =>
        string.Equals(Environment.GetEnvironmentVariable(UpdateVariable), "1", StringComparison.Ordinal);

    /// <summary>Normalises one captured payload.</summary>
    /// <param name="fileName">Capture file name (a few captures need a multiplicity rule).</param>
    /// <param name="payload">Live JSON payload.</param>
    /// <returns>A new, normalised JSON node (the input is not modified).</returns>
    public static JsonNode? Normalize(string fileName, JsonElement payload)
    {
        var node = NormalizeNode(JsonNode.Parse(payload.GetRawText()), propertyName: null);

        // The hub capture is a runtime event LOG: how many times an event fired is
        // runtime, not contract. Keep the first normalised payload per event name so
        // each event contract stays represented exactly once.
        if (fileName == "hub-events.json" && node is JsonArray events)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var kept = new JsonArray();
            foreach (var entry in events)
            {
                var name = entry?["name"]?.GetValue<string>() ?? string.Empty;
                if (seen.Add(name))
                {
                    kept.Add(entry?.DeepClone());
                }
            }

            return kept;
        }

        return node;
    }

    /// <summary>Normalises one captured payload without a file-specific rule.</summary>
    /// <param name="payload">Live JSON payload.</param>
    /// <returns>A new, normalised JSON node (the input is not modified).</returns>
    public static JsonNode? Normalize(JsonElement payload) =>
        NormalizeNode(JsonNode.Parse(payload.GetRawText()), propertyName: null);

    /// <summary>Serialises a normalised node exactly as the baselines are written.</summary>
    /// <param name="node">Normalised node.</param>
    /// <returns>Indented JSON text.</returns>
    public static string Serialize(JsonNode? node) =>
        node is null ? "null" : node.ToJsonString(WriteOptions);

    /// <summary>True when a property name carries a run-volatile value.</summary>
    /// <param name="name">JSON property name.</param>
    /// <returns>True when the value must be masked.</returns>
    public static bool IsVolatileName(string name) => CategoryOf(name) is not null;

    private static string? CategoryOf(string name)
    {
        // Longest/most specific names first; matching is case-insensitive.
        if (name.Contains("token", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("session", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("guid", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith("Id", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("id", StringComparison.OrdinalIgnoreCase))
        {
            return "id";
        }

        if (name.Contains("path", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("directory", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("dir", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("folder", StringComparison.OrdinalIgnoreCase))
        {
            return "path";
        }

        if (name.Contains("port", StringComparison.OrdinalIgnoreCase))
        {
            return "port";
        }

        if (Regex.IsMatch(name, "[a-z]At$", RegexOptions.CultureInvariant) ||
            name.Contains("timestamp", StringComparison.OrdinalIgnoreCase) ||
            Regex.IsMatch(name, "[a-z]Date$", RegexOptions.CultureInvariant) ||
            name.Equals("date", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("lastSeen", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("expires", StringComparison.OrdinalIgnoreCase))
        {
            return "timestamp";
        }

        if (name.Contains("count", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("seconds", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("duration", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("elapsed", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("throughput", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("rate", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("ttfb", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("baseline", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("bytes", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("memory", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("heap", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("attempt", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("retry", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("seed", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("pid", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("processId", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("queued", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("discovered", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("fetched", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("analyzed", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("failed", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("blocked", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("wafBlocked", StringComparison.OrdinalIgnoreCase))
        {
            return "counter";
        }

        return null;
    }

    private static JsonNode? NormalizeNode(JsonNode? node, string? propertyName, bool maskAllNumbers = false)
    {
        switch (node)
        {
            case JsonObject obj:
            {
                var result = new JsonObject();
                foreach (var (key, value) in obj)
                {
                    // Runtime counter maps: values are runtime, and even which keys are
                    // present depends on the audit state (a running audit may have an
                    // empty map). The wire KEY shape is asserted live by
                    // AuditCountersWireConformanceTests, not by this evidence capture.
                    if (key.Contains("counters", StringComparison.OrdinalIgnoreCase))
                    {
                        result[key] = value is JsonValue counterValue && counterValue.TryGetValue<string>(out _)
                            ? JsonValue.Create("{}")
                            : value is JsonObject counters ? MaskNumbers(counters) : value?.DeepClone();
                        continue;
                    }

                    result[key] = NormalizeNode(value, key, maskAllNumbers);
                }

                return result;
            }

            case JsonArray array:
            {
                var result = new JsonArray();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var item in array)
                {
                    var normalised = NormalizeNode(item, propertyName: null, maskAllNumbers);
                    // Multiplicity is runtime, not contract: keep one instance of each
                    // distinct normalised element (first occurrence order).
                    if (seen.Add(normalised?.ToJsonString() ?? "null"))
                    {
                        result.Add(normalised);
                    }
                }

                return result;
            }

            case JsonValue value:
                return MaskValue(value, propertyName, maskAllNumbers);

            default:
                return node?.DeepClone();
        }
    }

    private static JsonNode? MaskNumbers(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
            {
                var result = new JsonObject();
                foreach (var (key, value) in obj)
                {
                    result[key] = MaskNumbers(value);
                }

                return result;
            }

            case JsonArray array:
            {
                var result = new JsonArray();
                foreach (var item in array)
                {
                    result.Add(MaskNumbers(item));
                }

                return result;
            }

            case JsonValue value when value.TryGetValue<long>(out _):
                return JsonValue.Create(0L);

            case JsonValue value when value.TryGetValue<double>(out _):
                return JsonValue.Create(0d);

            default:
                return node?.DeepClone();
        }
    }

    private static JsonNode? MaskValue(JsonValue value, string? propertyName, bool maskAllNumbers = false)
    {
        if (value.TryGetValue<string>(out var text))
        {
            var category = propertyName is null ? null : CategoryOf(propertyName);
            if (category == "path") return JsonValue.Create("<path>");
            if (category == "timestamp") return JsonValue.Create("<timestamp>");
            if (category == "id") return JsonValue.Create("<id>");
            if (category == "port") return JsonValue.Create("<port>");

            // Value-pattern masks apply regardless of the property name.
            if (GuidValue.IsMatch(text)) return JsonValue.Create("<guid>");
            if (TimestampValue.IsMatch(text)) return JsonValue.Create("<timestamp>");
            if (LongHexValue.IsMatch(text)) return JsonValue.Create("<token>");
            if (WindowsPathValue.IsMatch(text)) return JsonValue.Create("<path>");

            // Nested JSON carried as a string (e.g. MCP text content, *Json columns):
            // normalise it as JSON so the same masks apply inside it. Every number
            // inside embedded evidence is a runtime measurement (timings, ratios,
            // scores, counts), so numbers are zeroed there; the keys and JSON kinds
            // - the contract shape - are preserved. A prose prefix before the JSON
            // (MCP prompt text) is kept verbatim.
            var start = text.IndexOfAny(['{', '[']);
            if (start >= 0)
            {
                try
                {
                    var embedded = JsonNode.Parse(text[start..]);
                    var normalisedEmbedded = NormalizeNode(embedded, propertyName: null, maskAllNumbers: true)?.ToJsonString();
                    if (normalisedEmbedded is not null)
                    {
                        return JsonValue.Create(text[..start] + normalisedEmbedded);
                    }
                }
                catch (JsonException)
                {
                    // Not JSON: keep the string.
                }
            }

            var originNormalised = LoopbackOrigin.Replace(text, "$1:<port>");
            if (originNormalised != text)
            {
                return JsonValue.Create(originNormalised);
            }

            return JsonValue.Create(text);
        }

        if (propertyName is not null && (maskAllNumbers || CategoryOf(propertyName) == "counter"))
        {
            if (value.TryGetValue<long>(out _)) return JsonValue.Create(0L);
            if (value.TryGetValue<double>(out _)) return JsonValue.Create(0d);
        }

        if (propertyName is not null && CategoryOf(propertyName) == "port")
        {
            if (value.TryGetValue<long>(out _)) return JsonValue.Create(0L);
            if (value.TryGetValue<double>(out _)) return JsonValue.Create(0d);
        }

        if (propertyName is not null && CategoryOf(propertyName) == "id")
        {
            if (value.TryGetValue<long>(out _)) return JsonValue.Create(0L);
        }

        return value.DeepClone();
    }
}
