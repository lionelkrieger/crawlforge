using System.Text.Json;
using CrawlForge.Crawler.Rendering.ClickDiscovery;

namespace CrawlForge.Crawler.Tests.ClickDiscovery;

/// <summary>
/// Scripted live-page double for deterministic click-discovery component tests
/// (the engine logic is proven without a real browser). Dispatches on the DOM
/// script markers, simulates click outcomes (URL change / state mutation /
/// no-op / missing), and records every clicked selector so the safety assertion
/// "destructive controls never triggered" is directly observable.
/// </summary>
internal sealed class ScriptedClickPage : IClickDiscoveryPage
{
    private static readonly JsonSerializerOptions CamelCase = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public List<Dictionary<string, object?>> Candidates { get; } = [];
    public Dictionary<string, ClickOutcome> Outcomes { get; } = new(StringComparer.Ordinal);
    public ClickOutcome DefaultOutcome { get; set; } = new();
    public string CurrentUrl { get; set; } = "http://127.0.0.1:47311/spa/";
    public long Mutations { get; set; }
    public List<string> ClickedSelectors { get; } = [];
    public bool GateEnabled { get; private set; }
    public int BlockedNonGet { get; set; }

    public int BlockedNonGetRequests => BlockedNonGet;

    public void AddCandidate(
        string tag, string id, string role, string type, string text, string dataRoute, string href,
        string selector, string signature, string ariaLabel = "", string title = "", string value = "")
    {
        Candidates.Add(new Dictionary<string, object?>
        {
            ["tag"] = tag,
            ["id"] = id,
            ["role"] = role,
            ["type"] = type,
            ["text"] = text,
            ["ariaLabel"] = ariaLabel,
            ["title"] = title,
            ["value"] = value,
            ["dataRoute"] = dataRoute,
            ["href"] = href,
            ["selector"] = selector,
            ["signature"] = signature,
        });
    }

    public Task<JsonElement> EvaluateAsync(string expression, CancellationToken cancellationToken = default) =>
        Task.FromResult(Evaluate(expression));

    /// <summary>Synchronous evaluate core (the scripted page completes instantly).</summary>
    public JsonElement Evaluate(string expression)
    {
        if (expression.StartsWith(ClickDiscoveryDomScripts.EnumMarker, StringComparison.Ordinal))
        {
            return JsonSerializer.SerializeToElement(Candidates, CamelCase);
        }

        if (expression.StartsWith(ClickDiscoveryDomScripts.ClickMarker, StringComparison.Ordinal))
        {
            var selector = ExtractSelector(expression);
            ClickedSelectors.Add(selector);
            var outcome = Outcomes.TryGetValue(selector, out var o) ? o : DefaultOutcome;
            if (outcome.Clicked)
            {
                if (outcome.NewUrl is not null)
                {
                    CurrentUrl = outcome.NewUrl;
                }

                Mutations += outcome.MutationDelta;
            }

            return JsonSerializer.SerializeToElement(new Dictionary<string, object?> { ["clicked"] = outcome.Clicked }, CamelCase);
        }

        if (expression.StartsWith(ClickDiscoveryDomScripts.StateMarker, StringComparison.Ordinal))
        {
            return JsonSerializer.SerializeToElement(new Dictionary<string, object?>
            {
                ["url"] = CurrentUrl,
                ["mutations"] = Mutations,
            }, CamelCase);
        }

        return default;
    }

    public Task<string> GetCurrentUrlAsync(CancellationToken cancellationToken = default) => Task.FromResult(CurrentUrl);

    public Task EnableNonGetSafetyGateAsync(CancellationToken cancellationToken = default)
    {
        GateEnabled = true;
        return Task.CompletedTask;
    }

    private static string ExtractSelector(string script)
    {
        const string anchor = "document.querySelector(";
        var anchorIndex = script.IndexOf(anchor, StringComparison.Ordinal);
        if (anchorIndex < 0)
        {
            return string.Empty;
        }

        var i = anchorIndex + anchor.Length;
        while (i < script.Length && char.IsWhiteSpace(script[i]))
        {
            i++;
        }

        if (i >= script.Length || script[i] != '"')
        {
            return string.Empty;
        }

        var start = i;
        i++;
        while (i < script.Length)
        {
            if (script[i] == '\\')
            {
                i += 2;
                continue;
            }

            if (script[i] == '"')
            {
                i++;
                break;
            }

            i++;
        }

        var literal = script[start..i];
        return JsonSerializer.Deserialize<string>(literal) ?? string.Empty;
    }
}

/// <summary>A scripted click outcome.</summary>
/// <param name="NewUrl">The URL after the click (null = no URL change).</param>
/// <param name="MutationDelta">DOM mutations added by the click.</param>
/// <param name="Clicked">Whether the element existed and was clicked.</param>
internal sealed record ClickOutcome(string? NewUrl = null, long MutationDelta = 0, bool Clicked = true);
