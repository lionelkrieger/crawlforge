using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Constants;

namespace CrawlForge.Audit.Indexability.SiteTypes;

/// <summary>
/// Site-type rule family (FS-CRAWL-001 §7.19, CR-009; WP-11-01): hash-route
/// detection, client-side redirect detection, postback navigation detection
/// and ViewState weight — the four site-type rule keys locked by WP-11-A1
/// (D-028 R2). Composes the four detectors as one per-URL
/// <see cref="IAuditRuleAnalyzer"/> for the audit rule host.
/// </summary>
/// <remarks>
/// <para>
/// Pure and offline: every rule is a function of the stored page context
/// (documents, configuration snapshot, captured waterfall) — no network, no
/// database reads — so re-audits recompute identically (§9.6). Thread-safe:
/// no mutable instance state.
/// </para>
/// <para>
/// Single-producer boundaries (D-028 R9): rendered soft-404 stays with the
/// phase-10 <c>Soft404Detector</c> pipeline step, service-worker notices stay
/// with <c>ResponseRenderedComparer</c>, and cookieless-session normalization
/// stays with the canonicalization seam. This family NEVER emits those keys.
/// </para>
/// <para>
/// Registration (DI + AuditRuleHost adapter list + AuditRuleCatalog seeding)
/// is WP-11-05's wiring seam; the detection accessors below expose the reusable
/// facts (hash routes, redirect targets, postback inventory rows) for that
/// wiring and for the capture-side seams.
/// </para>
/// </remarks>
public sealed class SiteTypeRuleAnalyzer : IAuditRuleAnalyzer
{
    private static readonly IReadOnlyList<string> RuleKeys =
    [
        FindingRuleKeys.SpaHashRoute,
        FindingRuleKeys.RedirectClientSide,
        FindingRuleKeys.NavigationPostback,
        FindingRuleKeys.PerformanceViewstateWeight,
    ];

    private readonly HashRouteDetector _hashRoute;
    private readonly ClientSideRedirectDetector _clientRedirect;
    private readonly PostbackNavigationDetector _postback;
    private readonly ViewStateWeightAnalyzer _viewState;

    /// <summary>Creates the family with local configuration.</summary>
    /// <param name="options">Site-type options; null uses bundled defaults.</param>
    /// <exception cref="ArgumentOutOfRangeException">An option bound is invalid.</exception>
    public SiteTypeRuleAnalyzer(SiteTypeOptions? options = null)
    {
        _hashRoute = new HashRouteDetector(options);
        _clientRedirect = new ClientSideRedirectDetector(options);
        _postback = new PostbackNavigationDetector(options);
        _viewState = new ViewStateWeightAnalyzer(options);
    }

    /// <inheritdoc />
    public IReadOnlyList<string> SupportedRuleKeys => RuleKeys;

    /// <inheritdoc />
    public Task<IReadOnlyList<FindingDraft>> AnalyzeAsync(PageAuditContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var findings = new List<FindingDraft>();

        if (_hashRoute.CreateFinding(context, _hashRoute.DetectRoutes(context)) is { } hashFinding)
        {
            findings.Add(hashFinding);
        }

        findings.AddRange(_clientRedirect.CreateFindings(context, _clientRedirect.DetectRedirects(context)));

        if (_postback.CreateFinding(context, _postback.DetectPostbacks(context)) is { } postbackFinding)
        {
            findings.Add(postbackFinding);
        }

        if (_viewState.CreateFinding(context, _viewState.Measure(context)) is { } viewStateFinding)
        {
            findings.Add(viewStateFinding);
        }

        return Task.FromResult<IReadOnlyList<FindingDraft>>(findings);
    }

    /// <summary>
    /// The distinct hash routes referenced by the page (reusable fact for the
    /// hash-route capture seam; detection never crawls).
    /// </summary>
    /// <param name="context">Stored page context.</param>
    /// <returns>Hash-route detection result.</returns>
    public HashRouteDetection DetectHashRoutes(PageAuditContext context) => _hashRoute.DetectRoutes(context);

    /// <summary>
    /// The client-side redirects evidenced by the page (reusable fact for the
    /// redirect-chain seam: distinct redirect type with target and timing).
    /// </summary>
    /// <param name="context">Stored page context.</param>
    /// <returns>Client-side redirect detection result.</returns>
    public ClientSideRedirectDetection DetectClientSideRedirects(PageAuditContext context) => _clientRedirect.DetectRedirects(context);

    /// <summary>
    /// The postback controls and locked-shape navigation-inventory rows
    /// (reusable fact for the WP-11-05 NavigationInventory artifact producer).
    /// </summary>
    /// <param name="context">Stored page context.</param>
    /// <returns>Postback detection result with inventory rows.</returns>
    public PostbackDetection DetectPostbacks(PageAuditContext context) => _postback.DetectPostbacks(context);

    /// <summary>
    /// The page's ViewState weight measurement (null when the page carries no
    /// ViewState hidden inputs).
    /// </summary>
    /// <param name="context">Stored page context.</param>
    /// <returns>The measurement, or null.</returns>
    public ViewStateMeasurement? MeasureViewState(PageAuditContext context) => _viewState.Measure(context);
}
