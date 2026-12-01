using System.Diagnostics;
using System.Text;
using System.Text.Json;
using CrawlForge.Contracts.Crawl;

namespace CrawlForge.Crawler.Rendering.ClickDiscovery;

/// <summary>
/// The bounded click-discovery engine (FS-CRAWL-001 §5.6.4, D-016/CR-009;
/// CAP-A-X17). After a page settles it enumerates navigation controls that have
/// no crawlable &lt;a href&gt;, NEVER triggers destructive-action patterns or form
/// submission controls, clicks the remaining controls within the per-page budget
/// and time budget, observes the resulting history/hash route changes, and
/// records every skipped/triggered control in the non-crawlable navigation
/// inventory. Discovered routes are handed off for frontier dispatch as
/// <see cref="DiscoverySource.Click"/> (WP-11-05, D-028 R6).
/// <para>
/// Two independent safety layers: (1) destructive controls are never clicked;
/// (2) the rendering control layer blocks every non-GET/HEAD request while
/// automated interaction runs (the gate is enabled before any click). Form
/// inputs are never filled.
/// </para>
/// </summary>
public interface IClickDiscoveryEngine
{
    /// <summary>Runs one click-discovery pass on a rendered page.</summary>
    /// <param name="page">The live page surface (CDP session or test double).</param>
    /// <param name="pageUrl">The page URL the controls are inventoried against.</param>
    /// <param name="settings">The click-discovery configuration.</param>
    /// <param name="dedup">The per-audit DOM-signature dedup set.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The discovery result (routes + inventory + safety facts).</returns>
    Task<ClickDiscoveryResult> RunAsync(
        IClickDiscoveryPage page,
        string pageUrl,
        ClickDiscoverySettings settings,
        ClickDiscoveryDedup dedup,
        CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="IClickDiscoveryEngine"/>
public sealed class ClickDiscoveryEngine : IClickDiscoveryEngine
{
    /// <summary>Inventory reason: a destructive-action pattern was matched (never triggered).</summary>
    public const string ReasonDestructive = "destructive-action pattern: never triggered";

    /// <summary>Inventory reason: a form-submission control (never triggered).</summary>
    public const string ReasonFormSubmission = "form submission control: never triggered";

    /// <summary>Inventory reason: the control was already triggered this audit (dedup).</summary>
    public const string ReasonDuplicate = "duplicate control (already triggered this audit)";

    /// <summary>Inventory reason: click discovery is disabled (non-crawlable navigation).</summary>
    public const string ReasonDisabled = "click-only route (click discovery disabled)";

    /// <summary>Inventory reason: the per-page click budget was exhausted.</summary>
    public const string ReasonBudget = "per-page click budget exceeded";

    /// <summary>Inventory reason: the per-page time budget was exhausted.</summary>
    public const string ReasonTimeBudget = "per-page time budget exceeded";

    /// <summary>Inventory reason: the control could not be clicked.</summary>
    public const string ReasonNotClickable = "control not clickable";

    /// <summary>Inventory reason: a click-only route discovered by click.</summary>
    public const string ReasonDiscovered = "click-only route (discovered by click)";

    /// <summary>Inventory reason: a state change with no URL change (unaddressable state).</summary>
    public const string ReasonStateChange = "state change without URL change";

    /// <summary>Inventory reason: the click produced no observable navigation.</summary>
    public const string ReasonNoNavigation = "no navigation observed";

    /// <inheritdoc />
    public async Task<ClickDiscoveryResult> RunAsync(
        IClickDiscoveryPage page,
        string pageUrl,
        ClickDiscoverySettings settings,
        ClickDiscoveryDedup dedup,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(dedup);

        var result = new ClickDiscoveryResult();
        var candidates = await EnumerateAsync(page, cancellationToken);

        // Layer 2: the non-GET/HEAD gate is active BEFORE any automated clicking.
        if (settings.Enabled)
        {
            await page.EnableNonGetSafetyGateAsync(cancellationToken);
        }

        var clock = Stopwatch.StartNew();
        foreach (var candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var control = FormatControl(candidate);
            var description = BuildDescription(candidate);

            // Layer 1: form-submission controls and destructive-action patterns
            // are NEVER triggered (§5.6.4). Inventoried with a reason. An actual
            // submit control (type=submit/image) is the distinct form-submission
            // category — a "Go" submit button is not itself a destructive action;
            // the destructive-pattern match applies to other controls' text/labels
            // (a non-submit control labelled "Submit"/"Delete"/"Place bet").
            if (IsFormSubmission(candidate))
            {
                result.InventoryRows.Add(new NavigationInventoryRow(control, ReasonFormSubmission, pageUrl));
                result.NeverTriggeredDestructive.Add(control);
                continue;
            }

            if (settings.IsDestructive(description))
            {
                result.InventoryRows.Add(new NavigationInventoryRow(control, ReasonDestructive, pageUrl));
                result.NeverTriggeredDestructive.Add(control);
                continue;
            }

            // §5.6.4 bounds: repeated components triggered once per audit.
            if (dedup.Contains(candidate.Signature))
            {
                result.InventoryRows.Add(new NavigationInventoryRow(control, ReasonDuplicate, pageUrl));
                continue;
            }

            // Discovery OFF: the same controls are reported as non-crawlable
            // navigation (no clicks, no gate).
            if (!settings.Enabled)
            {
                result.InventoryRows.Add(new NavigationInventoryRow(control, ReasonDisabled, pageUrl));
                continue;
            }

            if (result.ClicksTriggered >= settings.PerPageClickBudget)
            {
                result.InventoryRows.Add(new NavigationInventoryRow(control, ReasonBudget, pageUrl));
                continue;
            }

            if (clock.ElapsedMilliseconds >= settings.TimeBudgetMs)
            {
                result.InventoryRows.Add(new NavigationInventoryRow(control, ReasonTimeBudget, pageUrl));
                continue;
            }

            // Trigger the control and observe the result.
            var before = await ReadStateAsync(page, cancellationToken);
            var clicked = await ClickAsync(page, candidate.Selector, cancellationToken);
            result.ClicksTriggered++;
            dedup.Add(candidate.Signature);

            if (!clicked)
            {
                result.InventoryRows.Add(new NavigationInventoryRow(control, ReasonNotClickable, pageUrl));
                continue;
            }

            var after = await ReadStateAsync(page, cancellationToken);
            if (!string.Equals(after.Url, before.Url, StringComparison.Ordinal) && IsHttpUrl(after.Url))
            {
                // A history/hash route change → discovered by click (§5.6.4).
                result.DiscoveredRoutes.Add(new ClickDiscoveredRoute(after.Url, control, pageUrl));
                result.InventoryRows.Add(new NavigationInventoryRow(control, ReasonDiscovered, pageUrl));
            }
            else if (after.Mutations > before.Mutations)
            {
                // A state change without a URL change is an unaddressable state.
                result.InventoryRows.Add(new NavigationInventoryRow(control, ReasonStateChange, pageUrl));
            }
            else
            {
                result.InventoryRows.Add(new NavigationInventoryRow(control, ReasonNoNavigation, pageUrl));
            }
        }

        return result;
    }

    private static async Task<IReadOnlyList<Candidate>> EnumerateAsync(IClickDiscoveryPage page, CancellationToken cancellationToken)
    {
        var value = await page.EvaluateAsync(ClickDiscoveryDomScripts.EnumerateCandidates, cancellationToken);
        if (value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var candidates = new List<Candidate>();
        foreach (var element in value.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            candidates.Add(new Candidate(
                Tag: ReadString(element, "tag"),
                Id: ReadString(element, "id"),
                Role: ReadString(element, "role"),
                Type: ReadString(element, "type"),
                Text: ReadString(element, "text"),
                AriaLabel: ReadString(element, "ariaLabel"),
                Title: ReadString(element, "title"),
                Value: ReadString(element, "value"),
                DataRoute: ReadString(element, "dataRoute"),
                Href: ReadString(element, "href"),
                Selector: ReadString(element, "selector"),
                Signature: ReadString(element, "signature")));
        }

        return candidates;
    }

    private static async Task<(string Url, long Mutations)> ReadStateAsync(IClickDiscoveryPage page, CancellationToken cancellationToken)
    {
        var value = await page.EvaluateAsync(ClickDiscoveryDomScripts.ReadState, cancellationToken);
        if (value.ValueKind == JsonValueKind.Object)
        {
            var url = ReadString(value, "url");
            var mutations = value.TryGetProperty("mutations", out var m) && m.TryGetInt64(out var count) ? count : -1;
            if (!string.IsNullOrEmpty(url))
            {
                return (url, mutations);
            }
        }

        return (await page.GetCurrentUrlAsync(cancellationToken), -1);
    }

    private static async Task<bool> ClickAsync(IClickDiscoveryPage page, string selector, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(selector))
        {
            return false;
        }

        var value = await page.EvaluateAsync(ClickDiscoveryDomScripts.BuildClickScript(selector), cancellationToken);
        return value.ValueKind == JsonValueKind.Object
            && value.TryGetProperty("clicked", out var clicked)
            && clicked.ValueKind == JsonValueKind.True;
    }

    private static bool IsFormSubmission(Candidate candidate) =>
        string.Equals(candidate.Type, "submit", StringComparison.OrdinalIgnoreCase)
        || string.Equals(candidate.Type, "image", StringComparison.OrdinalIgnoreCase);

    private static bool IsHttpUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private static string BuildDescription(Candidate candidate)
    {
        // Text, label and attributes (§5.6.4): the destructive-pattern match
        // surface. Includes the id so id-bearing destructive controls are caught.
        var builder = new StringBuilder();
        Append(builder, candidate.Text);
        Append(builder, candidate.AriaLabel);
        Append(builder, candidate.Title);
        Append(builder, candidate.Value);
        Append(builder, candidate.DataRoute);
        Append(builder, candidate.Href);
        Append(builder, candidate.Id);
        Append(builder, candidate.Role);
        Append(builder, candidate.Type);
        return builder.ToString();
    }

    private static void Append(StringBuilder builder, string part)
    {
        if (!string.IsNullOrEmpty(part))
        {
            if (builder.Length > 0)
            {
                builder.Append(' ');
            }

            builder.Append(part);
        }
    }

    private static string FormatControl(Candidate candidate)
    {
        var builder = new StringBuilder(candidate.Tag);
        if (!string.IsNullOrEmpty(candidate.Id))
        {
            builder.Append('#').Append(candidate.Id);
        }

        if (!string.IsNullOrEmpty(candidate.Role))
        {
            builder.Append("[role=").Append(candidate.Role).Append(']');
        }

        if (!string.IsNullOrEmpty(candidate.Text))
        {
            builder.Append(" \"").Append(candidate.Text).Append('"');
        }

        return builder.ToString();
    }

    private static string ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private sealed record Candidate(
        string Tag,
        string Id,
        string Role,
        string Type,
        string Text,
        string AriaLabel,
        string Title,
        string Value,
        string DataRoute,
        string Href,
        string Selector,
        string Signature);
}
