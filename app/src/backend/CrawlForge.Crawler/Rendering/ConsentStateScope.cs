namespace CrawlForge.Crawler.Rendering;

/// <summary>
/// One page's consent-state application invocation (D-034, WP-11-05; FS-CRAWL-001
/// §14.2.1 consent-state rendering). The engine call site (Host/Execution) creates
/// this around a capture call; the ambient invocation flows through the standard
/// async/await chain into <see cref="CdpPageSession.CaptureAsync"/>, which applies
/// the state PRE-snapshot via the existing safety-gated
/// <see cref="CdpPageSession.ApplyConsentStateAsync"/> so the captured document and
/// network waterfall reflect the configured consent state.
/// <para>
/// Mirrors <c>ClickDiscoveryScope</c> (D-028 R5/R6 reconciliation): the frozen
/// <c>HeadlessRenderingPool</c> creates and disposes the page session privately, so
/// the engine call site cannot hand a live session to the applier post-hoc. AsyncLocal
/// is per-async-flow, so concurrent renders carry their own invocations. Additive only
/// (D-034): the snapshot logic, the click-discovery post-snapshot hook, the safety gate
/// and the pool are unchanged.
/// </para>
/// </summary>
public sealed class ConsentStateInvocation
{
    /// <summary>Creates the invocation.</summary>
    /// <param name="state">Consent state: none / accepted / rejected.</param>
    /// <param name="acceptSelector">Selector clicked for 'accepted', when any.</param>
    /// <param name="rejectSelector">Selector clicked for 'rejected', when any.</param>
    public ConsentStateInvocation(string state, string? acceptSelector, string? rejectSelector)
    {
        State = state;
        AcceptSelector = acceptSelector;
        RejectSelector = rejectSelector;
    }

    /// <summary>The consent state to apply before the snapshot.</summary>
    public string State { get; }

    /// <summary>Selector clicked for 'accepted', when any.</summary>
    public string? AcceptSelector { get; }

    /// <summary>Selector clicked for 'rejected', when any.</summary>
    public string? RejectSelector { get; }

    /// <summary>Whether a consent click was applied (set by the session).</summary>
    public bool Applied { get; set; }
}

/// <summary>
/// The ambient consent-state scope (D-034). WP-11-05 wraps a capture call in
/// <see cref="Begin"/>; the invocation flows into <c>CdpPageSession.CaptureAsync</c>,
/// which applies the state before snapshotting the audit document. Dispose the
/// returned handle to restore the previous scope (typically a <c>using</c>).
/// </summary>
public static class ConsentStateScope
{
    private static readonly AsyncLocal<ConsentStateInvocation?> Ambient = new();

    /// <summary>The invocation flowing through the current async context, when any.</summary>
    public static ConsentStateInvocation? Current => Ambient.Value;

    /// <summary>Begins an ambient consent-state scope.</summary>
    /// <param name="invocation">The invocation to flow into the render.</param>
    /// <returns>A handle restoring the previous scope on dispose.</returns>
    public static IDisposable Begin(ConsentStateInvocation invocation)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        var previous = Ambient.Value;
        Ambient.Value = invocation;
        return new Restore(previous);
    }

    private sealed class Restore(ConsentStateInvocation? previous) : IDisposable
    {
        public void Dispose() => Ambient.Value = previous;
    }
}