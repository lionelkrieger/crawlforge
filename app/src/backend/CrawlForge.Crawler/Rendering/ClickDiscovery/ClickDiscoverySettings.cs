using System.Text.Json.Nodes;

namespace CrawlForge.Crawler.Rendering.ClickDiscovery;

/// <summary>
/// Local click-discovery configuration (FS-CRAWL-001 §5.6.4, D-016/CR-009;
/// CAP-A-X17). Opt-in per configuration; the defaults preserve the spec
/// baseline (discovery OFF). Every knob is user-configured locally — nothing
/// is resolved remotely. The carrier is the additive <c>clickDiscovery</c>
/// JSON member of the existing configuration behavior document
/// (<c>scope_rules_json</c>, WP-11-A1/D-028 R4); this type is the engine-side
/// projection of that carrier and stays independent of the API wire type.
/// <para>
/// SAFETY (§5.6.4, mandatory): the destructive-action pattern list is never
/// triggered. The built-in list below is the spec's example set; the user may
/// extend it per project via <see cref="SafetyExclusions"/>. Matching is
/// deliberately broad (case-insensitive containment over a control's text,
/// label and attributes): a false positive only SKIPS a control (safe), while
/// a false negative could trigger a destructive action (never acceptable).
/// </para>
/// </summary>
public sealed class ClickDiscoverySettings
{
    /// <summary>Default maximum triggered elements per page (§5.6.4 bounds).</summary>
    public const int DefaultPerPageClickBudget = 12;

    /// <summary>Default maximum click depth from a crawled URL (§5.6.4 bounds).</summary>
    public const int DefaultMaxClickDepth = 1;

    /// <summary>Default per-page time budget in milliseconds (§5.6.4 bounds).</summary>
    public const int DefaultTimeBudgetMs = 5000;

    /// <summary>
    /// The built-in destructive-action pattern list (§5.6.4 example set:
    /// logout, sign out, delete, remove, deposit, withdraw, bet, place, buy,
    /// checkout, pay, submit). Controls whose text/label/attributes contain
    /// any of these (case-insensitive) are NEVER triggered. The list is
    /// configurable and extendable per project.
    /// </summary>
    public static IReadOnlyList<string> BuiltInDestructivePatterns { get; } =
    [
        "logout",
        "log out",
        "sign out",
        "signout",
        "sign off",
        "delete",
        "remove",
        "deposit",
        "withdraw",
        "withdrawal",
        "bet",
        "place bet",
        "place",
        "buy",
        "purchase",
        "checkout",
        "check out",
        "pay",
        "payment",
        "submit",
        "transfer",
        "unsubscribe",
        "deactivate",
        "cancel account",
        "close account",
        "confirm order",
        "place order",
        "add to cart",
        "book now",
        "reserve now",
    ];

    /// <summary>Whether click discovery runs after a page settles. Default OFF (baseline).</summary>
    public bool Enabled { get; init; }

    /// <summary>Maximum triggered elements per page (§5.6.4). Default <see cref="DefaultPerPageClickBudget"/>.</summary>
    public int PerPageClickBudget { get; init; } = DefaultPerPageClickBudget;

    /// <summary>Maximum click depth from a crawled URL (§5.6.4). Default <see cref="DefaultMaxClickDepth"/>.</summary>
    public int MaxClickDepth { get; init; } = DefaultMaxClickDepth;

    /// <summary>Per-page time budget in milliseconds (§5.6.4). Default <see cref="DefaultTimeBudgetMs"/>.</summary>
    public int TimeBudgetMs { get; init; } = DefaultTimeBudgetMs;

    /// <summary>
    /// Destructive-action patterns whose matching controls are never triggered
    /// (§5.6.4). Null/empty applies the built-in list; a non-empty user list
    /// EXTENDS the built-in list (the built-in safety floor is never removed).
    /// </summary>
    public IReadOnlyList<string>? SafetyExclusions { get; init; }

    /// <summary>
    /// The effective destructive-action pattern list: the built-in safety floor
    /// PLUS any user-configured extensions (§5.6.4 "configurable and can be
    /// extended per project"). The built-in patterns can never be disabled.
    /// </summary>
    public IReadOnlyList<string> EffectiveDestructivePatterns
    {
        get
        {
            if (SafetyExclusions is null || SafetyExclusions.Count == 0)
            {
                return BuiltInDestructivePatterns;
            }

            var combined = new List<string>(BuiltInDestructivePatterns.Count + SafetyExclusions.Count);
            combined.AddRange(BuiltInDestructivePatterns);
            foreach (var pattern in SafetyExclusions)
            {
                if (!string.IsNullOrWhiteSpace(pattern))
                {
                    combined.Add(pattern.Trim());
                }
            }

            return combined;
        }
    }

    /// <summary>
    /// Whether a control's combined text/label/attribute description matches a
    /// destructive-action pattern (§5.6.4). Case-insensitive containment over
    /// the normalized description; broad by design (safety-first).
    /// </summary>
    /// <param name="controlDescription">The control's text, label and attributes, combined.</param>
    /// <returns>True when the control must NEVER be triggered.</returns>
    public bool IsDestructive(string? controlDescription)
    {
        if (string.IsNullOrWhiteSpace(controlDescription))
        {
            return false;
        }

        var normalized = Normalize(controlDescription);
        foreach (var pattern in EffectiveDestructivePatterns)
        {
            var needle = Normalize(pattern);
            if (needle.Length > 0 && normalized.Contains(needle, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Projects the additive <c>clickDiscovery</c> behavior-document member
    /// (WP-11-A1/D-028 R4) onto engine settings. Absent/null document keeps the
    /// baseline defaults (discovery OFF). Absent/null knobs keep their defaults;
    /// <c>safetyExclusions</c> extends the built-in list.
    /// </summary>
    /// <param name="clickDiscovery">The <c>behavior["clickDiscovery"]</c> object, when any.</param>
    /// <returns>The engine settings.</returns>
    public static ClickDiscoverySettings FromBehaviorDocument(JsonObject? clickDiscovery)
    {
        if (clickDiscovery is null)
        {
            return new ClickDiscoverySettings();
        }

        var enabled = clickDiscovery["enabled"]?.GetValue<bool>() ?? false;
        var budget = clickDiscovery["perPageClickBudget"]?.GetValue<int>() ?? DefaultPerPageClickBudget;
        var exclusions = ReadStringArray(clickDiscovery["safetyExclusions"] as JsonArray);

        return new ClickDiscoverySettings
        {
            Enabled = enabled,
            PerPageClickBudget = budget < 1 ? DefaultPerPageClickBudget : budget,
            SafetyExclusions = exclusions,
        };
    }

    private static IReadOnlyList<string>? ReadStringArray(JsonArray? array)
    {
        if (array is null || array.Count == 0)
        {
            return null;
        }

        var list = new List<string>(array.Count);
        foreach (var node in array)
        {
            if (node is JsonValue value && value.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text))
            {
                list.Add(text);
            }
        }

        return list.Count == 0 ? null : list;
    }

    private static string Normalize(string text)
    {
        // Lower-case and collapse whitespace so "Place  bet" / "PLACE BET"
        // match the same pattern. Containment is intentionally broad.
        var lower = text.ToLowerInvariant();
        var builder = new System.Text.StringBuilder(lower.Length);
        var lastWasSpace = false;
        foreach (var ch in lower)
        {
            if (char.IsWhiteSpace(ch))
            {
                if (!lastWasSpace && builder.Length > 0)
                {
                    builder.Append(' ');
                }

                lastWasSpace = true;
            }
            else
            {
                builder.Append(ch);
                lastWasSpace = false;
            }
        }

        return builder.ToString().Trim();
    }
}
