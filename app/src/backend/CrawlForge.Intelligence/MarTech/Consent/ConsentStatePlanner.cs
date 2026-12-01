using System.Text.RegularExpressions;
using CrawlForge.Contracts.Constants;

namespace CrawlForge.Intelligence.MarTech.Consent;

/// <summary>
/// One URL offered to the consent-state planner (FS-CRAWL-002 §14.2.1; WP-11-03).
/// A lightweight input so the planner stays pure and testable; the engine maps
/// URL records onto it. <paramref name="Path"/> drives the "one per URL pattern"
/// sampling granularity.
/// </summary>
/// <param name="Url">Canonical URL.</param>
/// <param name="Path">URL path (pattern grouping key source).</param>
public sealed record ConsentStateUrlInput(string Url, string Path);

/// <summary>
/// The consent states one URL is rendered in (WP-11-03). Sampled URLs carry every
/// selected state; non-sampled URLs carry only the no-interaction state, which is
/// the content-analysis baseline (§14.2.1: "content analysis uses the no interaction
/// render, which matches what search-engine crawlers see").
/// </summary>
/// <param name="Url">Canonical URL.</param>
/// <param name="Path">URL path.</param>
/// <param name="States">Ordered state tokens to render (none first).</param>
public sealed record ConsentStateUrlAssignment(string Url, string Path, IReadOnlyList<string> States);

/// <summary>
/// The multi-state rendering plan (FS-CRAWL-002 §14.2.1; WP-11-03). Consumed by the
/// engine render-loop dispatch (WP-11-05) and the CDP consent-application seam
/// (WP-11-02) — this component only SELECTS states and SAMPLES URLs; it performs no
/// rendering and raises no findings (the single tag-before-consent producer stays
/// <c>ConsentModeAnalyzer</c>, D-028 R8).
/// </summary>
/// <param name="States">Selected state tokens, none first.</param>
/// <param name="Assignments">Per-URL state assignments (every input URL appears once).</param>
/// <param name="MultiState">True when more than one state is selected.</param>
/// <param name="SampleCap">The sampling cap applied (≈20 default; ignored when every-URL).</param>
/// <param name="SampledUrlCount">Number of URLs rendered in all selected states.</param>
public sealed record ConsentStatePlan(
    IReadOnlyList<string> States,
    IReadOnlyList<ConsentStateUrlAssignment> Assignments,
    bool MultiState,
    int SampleCap,
    int SampledUrlCount);

/// <summary>
/// Builds the consent-state rendering plan from the LOCKED carrier (WP-11-A2) and
/// the crawled URL set (FS-CRAWL-002 §14.2.1; WP-11-03). When more than one state is
/// selected, multi-state rendering runs on a SAMPLE by default — about 20 URLs,
/// preferring one per URL pattern, configurable via the carrier's sampling cap — or
/// on every URL when the user chooses (<c>sampleEveryUrl</c>). With no carrier the
/// plan is the no-interaction baseline. Pure and offline; no rendering, no findings.
/// </summary>
public static class ConsentStatePlanner
{
    /// <summary>The §14.2.1 default multi-state sample size (about 20 URLs).</summary>
    public const int DefaultSampleSize = 20;

    private static readonly Regex DigitRun = new(@"\d+", RegexOptions.Compiled);

    /// <summary>
    /// Builds the plan. Null definitions → no-interaction-only baseline. The
    /// no-interaction state is always present and first (content-analysis baseline).
    /// </summary>
    /// <param name="definitions">Parsed carrier definitions, when configured.</param>
    /// <param name="urls">The crawled URL set, in crawl order.</param>
    /// <returns>The multi-state rendering plan.</returns>
    public static ConsentStatePlan BuildPlan(ConsentStateDefinitions? definitions, IReadOnlyList<ConsentStateUrlInput> urls)
    {
        ArgumentNullException.ThrowIfNull(urls);

        var states = NormalizeStates(definitions?.States);
        var multiState = states.Count > 1;
        var cap = definitions?.SampleSize is { } configured && configured >= 1 ? configured : DefaultSampleSize;
        var everyUrl = definitions?.SampleEveryUrl ?? false;

        // Single-state (none) or every-URL: every URL renders in all selected states.
        if (!multiState || everyUrl)
        {
            var all = urls.Select(u => new ConsentStateUrlAssignment(u.Url, u.Path, states)).ToList();
            return new ConsentStatePlan(states, all, multiState, cap, urls.Count);
        }

        // Multi-state sample: prefer one URL per distinct pattern, then fill to the cap.
        var sampled = SelectSample(urls, cap);
        var assignments = new List<ConsentStateUrlAssignment>(urls.Count);
        for (var index = 0; index < urls.Count; index++)
        {
            var url = urls[index];
            IReadOnlyList<string> urlStates = sampled.Contains(index) ? states : [ConsentStateTokens.None];
            assignments.Add(new ConsentStateUrlAssignment(url.Url, url.Path, urlStates));
        }

        return new ConsentStatePlan(states, assignments, multiState, cap, sampled.Count);
    }

    private static IReadOnlyList<string> NormalizeStates(IReadOnlyList<string>? states)
    {
        var ordered = new List<string>();
        if (states is not null)
        {
            foreach (var token in states)
            {
                if (ConsentStateTokens.All.Contains(token, StringComparer.Ordinal)
                    && !ordered.Contains(token, StringComparer.Ordinal))
                {
                    ordered.Add(token);
                }
            }
        }

        // Always keep none first (§14.2.1 content-analysis baseline).
        ordered.Remove(ConsentStateTokens.None);
        ordered.Insert(0, ConsentStateTokens.None);
        return ordered;
    }

    private static HashSet<int> SelectSample(IReadOnlyList<ConsentStateUrlInput> urls, int cap)
    {
        var sampled = new HashSet<int>();
        var seenPatterns = new HashSet<string>(StringComparer.Ordinal);

        // One per distinct URL pattern first (input order preserved).
        for (var index = 0; index < urls.Count && sampled.Count < cap; index++)
        {
            if (seenPatterns.Add(PatternKey(urls[index].Path)))
            {
                sampled.Add(index);
            }
        }

        // Fill remaining slots up to the cap.
        for (var index = 0; index < urls.Count && sampled.Count < cap; index++)
        {
            sampled.Add(index);
        }

        return sampled;
    }

    /// <summary>
    /// A URL-pattern proxy: digit runs collapse to a wildcard so /product/1 and
    /// /product/2 share a pattern (§14.2.1 "one per URL pattern"). Deterministic and
    /// local; the engine's richer pattern grouping may supersede this at dispatch.
    /// </summary>
    private static string PatternKey(string path) => DigitRun.Replace(path ?? string.Empty, "*");
}
