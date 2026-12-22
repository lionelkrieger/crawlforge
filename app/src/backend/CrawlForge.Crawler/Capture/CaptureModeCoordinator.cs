using System.Text;
using System.Text.Json;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;
using CrawlForge.Crawler.Rendering;
using Microsoft.Extensions.Logging;

namespace CrawlForge.Crawler.Capture;

/// <summary>
/// Capture-mode coordinator (FS-CRAWL-001 §5.6.1; WP-10-02). One instance per
/// audit, created from the frozen configuration snapshot. Implements the mode
/// semantics end to end: non-JS fetch only; JS renders every in-scope page; dual
/// stores both captures and compares every URL; adaptive samples per
/// URL-path-pattern group and switches materially-changed groups to rendered
/// capture. Manual per-pattern overrides win over adaptive switching and apply
/// on top of every mode. Render failures are isolated (§5.6.2); the dual-storage
/// threshold warns only — never a hard cap (exclusion #8).
/// <para>
/// WP-10-04: when the coordinator OWNS its pool (per-audit pool built from the
/// frozen CaptureSettings snapshot), it disposes that pool at audit end through
/// <see cref="DisposeAsync"/>; the shared singleton pool is never disposed here.
/// </para>
/// </summary>
public sealed class CaptureModeCoordinator : ICaptureModeCoordinator, IAsyncDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// D2 (WP-10-04 finish): headroom added to the render-wait hard cap when
    /// composing the overall render budget. <see cref="HeadlessRenderingPool"/>
    /// applies <see cref="RenderRequest.TimeoutSeconds"/> to the WHOLE render —
    /// cold browser launch + context + navigation + the wait rule + capture —
    /// not just the wait phase. Setting the budget equal to the hard cap made
    /// every page that settles AT the hard cap (e.g. a live-websocket page whose
    /// DOM mutates faster than the quiet window, so the wait always runs to the
    /// cap) exceed the budget once launch/navigation overhead is added, time
    /// out, and silently keep its raw capture. The shared pool's 30s default
    /// rendered the same page (~20.8s) because 30 > 20s cap + overhead. This
    /// headroom restores that margin for the per-audit pool while keeping the
    /// wait rule itself (quiet/hard cap) untouched (§5.6.2).
    /// </summary>
    private const int RenderBudgetHeadroomSeconds = 10;

    private readonly IRenderingPool _pool;
    private readonly ITolerantDomParser _parser;
    private readonly IContentStore _contentStore;
    private readonly IReadRepository<UrlRecordDto>? _urlReads;
    private readonly IWriteRepository<UrlRecordDto>? _urlWrites;
    private readonly ICaptureSnippetExecutor? _snippetExecutor;
    private readonly ILogger? _logger;
    private readonly CaptureSettings _settings;
    private readonly int _sampleSize;
    private readonly Dictionary<string, AdaptiveGroupState> _groups = new(StringComparer.Ordinal);
    private readonly List<FindingDraft> _auditFindings = [];
    private readonly bool _ownsPool;
    private long _dualStoredBytes;
    private bool _dualStorageWarned;
    private bool _poolDisposed;

    // A2a (§5.6.3): lazy browser-identity resolver for the per-URL stamp. The
    // local fallback chain is deterministic, so resolving once per coordinator
    // (audit) yields the same identity the rendering pre-flight recorded on the
    // audit row. Null when no local browser resolves (baseline-preserving).
    private ResolvedBrowser? _resolvedBrowser;
    private bool _browserResolved;

    /// <inheritdoc />
    public CaptureMode Mode { get; }

    /// <summary>Creates a coordinator for one audit.</summary>
    /// <param name="mode">Capture mode (null configuration maps to NonJs upstream).</param>
    /// <param name="settings">Capture settings (null applies the locked defaults).</param>
    /// <param name="pool">Locked rendering pool (WP-10-01 CDP implementation in production).</param>
    /// <param name="parser">Tolerant DOM parser for the post-render HTML.</param>
    /// <param name="contentStore">Artifact store (RenderedDom / NetworkWaterfall / Screenshot).</param>
    /// <param name="urlReads">Optional URL read repository (CaptureSource stamping).</param>
    /// <param name="urlWrites">Optional URL write repository (CaptureSource stamping).</param>
    /// <param name="snippetExecutor">Optional capture-time snippet executor (§7.17).</param>
    /// <param name="logger">Optional local-only logger.</param>
    /// <param name="ownsPool">True when the pool is a per-audit instance this
    /// coordinator must dispose at audit end (WP-10-04); the shared singleton
    /// pool is never owned.</param>
    public CaptureModeCoordinator(
        CaptureMode mode,
        CaptureSettings? settings,
        IRenderingPool pool,
        ITolerantDomParser parser,
        IContentStore contentStore,
        IReadRepository<UrlRecordDto>? urlReads = null,
        IWriteRepository<UrlRecordDto>? urlWrites = null,
        ICaptureSnippetExecutor? snippetExecutor = null,
        ILogger? logger = null,
        bool ownsPool = false)
    {
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(parser);
        ArgumentNullException.ThrowIfNull(contentStore);
        Mode = mode;
        _settings = settings ?? CaptureSettings.Default;
        _sampleSize = Math.Clamp(_settings.AdaptiveSampleSizePerGroup, CaptureDefaults.MinAdaptiveSampleSize, CaptureDefaults.MaxAdaptiveSampleSize);
        _pool = pool;
        _parser = parser;
        _contentStore = contentStore;
        _urlReads = urlReads;
        _urlWrites = urlWrites;
        _snippetExecutor = snippetExecutor;
        _logger = logger;
        _ownsPool = ownsPool;
    }

    /// <inheritdoc />
    public CaptureDecision Decide(string url)
    {
        ArgumentNullException.ThrowIfNull(url);
        string path = Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.AbsolutePath : url;
        string groupKey = UrlPathPatternGrouping.GroupKey(path);

        // Manual overrides win over adaptive switching and apply on top of every
        // mode (§5.6.1). First matching override in configuration order wins.
        if (_settings.PatternOverrides is { } overrides)
        {
            foreach (CapturePatternOverride o in overrides)
            {
                if (UrlPathPatternGrouping.Matches(o.Pattern, path))
                {
                    return o.Capture == PatternCaptureMode.Rendered
                        ? new CaptureDecision(true, "override:rendered", groupKey, OverrideApplied: true)
                        : new CaptureDecision(false, "override:non-rendered", groupKey, OverrideApplied: true);
                }
            }
        }

        return Mode switch
        {
            CaptureMode.Js => new CaptureDecision(true, "mode:js", groupKey, OverrideApplied: false),
            CaptureMode.Dual => new CaptureDecision(true, "mode:dual", groupKey, OverrideApplied: false),
            CaptureMode.Adaptive => DecideAdaptive(groupKey),
            _ => new CaptureDecision(false, "mode:non-js", groupKey, OverrideApplied: false),
        };
    }

    /// <inheritdoc />
    public async Task<RenderedCaptureOutcome> CaptureAsync(RenderedCaptureRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.RawDocument);
        cancellationToken.ThrowIfCancellationRequested();

        CaptureDecision decision = Decide(request.Url);
        string? rawServiceWorker = CaptureDocumentFacts.ServiceWorkerRegistration(request.RawDocument);

        if (!decision.ShouldRender)
        {
            // Explicit per-URL capture-source marking when a capture mode is
            // active; baseline non-JS keeps the documented null (= raw) sentinel
            // to avoid write amplification on the default mode.
            UrlRecordDto? rawRow = Mode == CaptureMode.NonJs
                ? null
                : await StampCaptureSourceAsync(request.UrlId, CaptureSource.Raw, cancellationToken).ConfigureAwait(false);
            var rawSnippets = await RunSnippetsAsync(request, renderedDocument: null, renderedPage: null, cancellationToken, rawRow).ConfigureAwait(false);
            return RawOutcome(decision, rawServiceWorker is not null, rawSnippets);
        }

        RenderedPage page;
        try
        {
            var renderRequest = new RenderRequest(
                request.Url,
                request.Device,
                request.InfiniteScroll,
                request.CaptureConsole,
                request.Stealth,
                // D2: the overall render budget must exceed the wait-rule hard
                // cap by the launch/navigation/capture headroom (see constant).
                TimeoutSeconds: Math.Max(1, _settings.RenderWaitHardCapMs / 1000) + RenderBudgetHeadroomSeconds);
            page = await _pool.RenderAsync(renderRequest, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // §5.6.2 failure isolation: a render failure never fails the crawl;
            // the URL keeps its raw capture.
            _logger?.LogWarning(ex, "Audit {AuditId}: render failed for {Url}; keeping raw capture.", request.AuditId, request.Url);
            UrlRecordDto? failedRow = Mode == CaptureMode.NonJs
                ? null
                : await StampCaptureSourceAsync(request.UrlId, CaptureSource.Raw, cancellationToken).ConfigureAwait(false);
            var failedSnippets = await RunSnippetsAsync(request, renderedDocument: null, renderedPage: null, cancellationToken, failedRow).ConfigureAwait(false);
            return RawOutcome(decision, rawServiceWorker is not null, failedSnippets, renderFailureReason: ex.Message);
        }

        DomDocument renderedDocument = _parser.Parse(page.Html, request.Url);
        long storedBytes = await PersistRenderedArtifactsAsync(request, page, cancellationToken).ConfigureAwait(false);

        MaterialChangeFact material = EvaluateMaterialChange(
            request.RawDocument, renderedDocument, request.Url, decision.GroupKey, _settings.MaterialChangeWordCountThreshold);
        IReadOnlyList<RenderedLinkCandidate> renderedOnlyLinks =
            CaptureDocumentFacts.RenderedOnlyLinks(request.RawDocument, renderedDocument, request.Url);
        string? renderedServiceWorker = CaptureDocumentFacts.ServiceWorkerRegistration(renderedDocument);
        bool serviceWorker = rawServiceWorker is not null || renderedServiceWorker is not null;

        CaptureSource source = decision.Reason is "mode:dual" or "adaptive:sample"
            ? CaptureSource.Both
            : CaptureSource.Rendered;

        // Adaptive state advance + template-switch finding (§5.6.1).
        if (Mode == CaptureMode.Adaptive && !decision.OverrideApplied && decision.Reason == "adaptive:sample")
        {
            AdaptiveGroupState group = Group(decision.GroupKey);
            group.SampledCount++;
            if (material.IsMaterial && !group.Switched)
            {
                group.Switched = true;
                group.SampleUrls.Add(request.Url);
                _auditFindings.Add(TemplateSwitchFinding(request, material, group));
                _logger?.LogInformation(
                    "Audit {AuditId}: adaptive group {Group} switched to rendered capture (material change on {Url}).",
                    request.AuditId, decision.GroupKey, request.Url);
            }
            else if (!group.Switched)
            {
                group.SampleUrls.Add(request.Url);
            }
        }

        // Dual storage accounting: WARNING above the configurable threshold,
        // never a hard cap (§5.6.1, exclusion #8).
        if (Mode == CaptureMode.Dual)
        {
            _dualStoredBytes += request.RawBodyBytes + storedBytes;
            if (!_dualStorageWarned && _dualStoredBytes > _settings.DualStorageWarningThresholdBytes)
            {
                _dualStorageWarned = true;
                _auditFindings.Add(DualStorageWarningFinding(request.AuditId));
            }
        }

        UrlRecordDto? urlRow = await StampCaptureSourceAsync(request.UrlId, source, cancellationToken).ConfigureAwait(false);
        var snippets = await RunSnippetsAsync(request, renderedDocument, page, cancellationToken, urlRow).ConfigureAwait(false);

        return new RenderedCaptureOutcome(
            source,
            Rendered: true,
            renderedDocument,
            page.Html,
            page,
            renderedOnlyLinks,
            Findings: [],
            material,
            snippets,
            serviceWorker,
            RenderFailureReason: null,
            decision);
    }

    /// <inheritdoc />
    public IReadOnlyList<FindingDraft> DrainAuditFindings()
    {
        if (_auditFindings.Count == 0)
        {
            return [];
        }

        var drained = _auditFindings.ToArray();
        _auditFindings.Clear();
        return drained;
    }

    /// <summary>
    /// Disposes the per-audit rendering pool this coordinator owns (WP-10-04).
    /// The shared singleton pool (non-JS audits, single-page analyzer, tools) is
    /// never disposed here. Idempotent; disposal failures surface to the caller,
    /// which logs them without failing the audit.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (!_ownsPool || _poolDisposed)
        {
            return;
        }

        _poolDisposed = true;
        if (_pool is IAsyncDisposable disposable)
        {
            await disposable.DisposeAsync().ConfigureAwait(false);
        }
    }

    private CaptureDecision DecideAdaptive(string groupKey)
    {
        AdaptiveGroupState group = Group(groupKey);
        if (group.Switched)
        {
            return new CaptureDecision(true, "adaptive:switched", groupKey, OverrideApplied: false);
        }

        return group.SampledCount < _sampleSize
            ? new CaptureDecision(true, "adaptive:sample", groupKey, OverrideApplied: false)
            : new CaptureDecision(false, "adaptive:raw", groupKey, OverrideApplied: false);
    }

    private AdaptiveGroupState Group(string groupKey)
    {
        if (!_groups.TryGetValue(groupKey, out AdaptiveGroupState? group))
        {
            group = new AdaptiveGroupState();
            _groups[groupKey] = group;
        }

        return group;
    }

    private static RenderedCaptureOutcome RawOutcome(
        CaptureDecision decision,
        bool serviceWorker,
        IReadOnlyList<CaptureSnippetOutcome> snippets,
        string? renderFailureReason = null) =>
        new(
            CaptureSource.Raw,
            Rendered: false,
            RenderedDocument: null,
            RenderedHtml: null,
            RenderedPage: null,
            RenderedOnlyLinks: [],
            Findings: [],
            MaterialChange: null,
            snippets,
            serviceWorker,
            renderFailureReason,
            decision);

    private async Task<long> PersistRenderedArtifactsAsync(RenderedCaptureRequest request, RenderedPage page, CancellationToken ct)
    {
        long bytes = 0;

        // Rendered DOM snapshot (the analysed document in JS capture; the second
        // capture in dual/adaptive-sample). BuildStoredContextAsync reloads this
        // artifact as PageAuditContext.RenderedDocument.
        using (var domStream = new MemoryStream(Encoding.UTF8.GetBytes(page.Html)))
        {
            ContentArtifactDto dom = await _contentStore.PutAsync(request.AuditId, request.UrlId, ContentArtifactKind.RenderedDom, domStream, ct).ConfigureAwait(false);
            bytes += dom.SizeBytes;
        }

        // CR-006: rendered traffic is captured directly by the rendering control
        // layer (CDP Network domain → RenderedPage.NetworkWaterfall). The
        // waterfall artifact is persisted from that capture, never the proxy.
        if (page.NetworkWaterfall is { } waterfall)
        {
            using var waterfallStream = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(waterfall, JsonOptions));
            ContentArtifactDto row = await _contentStore.PutAsync(request.AuditId, request.UrlId, ContentArtifactKind.NetworkWaterfall, waterfallStream, ct).ConfigureAwait(false);
            bytes += row.SizeBytes;
        }

        if (page.DataLayer is { } dataLayer)
        {
            using var dataLayerStream = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(dataLayer, JsonOptions));
            ContentArtifactDto row = await _contentStore.PutAsync(request.AuditId, request.UrlId,
                ContentArtifactKind.RenderedDataLayer, dataLayerStream, ct).ConfigureAwait(false);
            bytes += row.SizeBytes;
        }

        if (page.Screenshot.Length > 0)
        {
            using var screenshotStream = new MemoryStream(page.Screenshot.ToArray());
            ContentArtifactDto row = await _contentStore.PutAsync(request.AuditId, request.UrlId, ContentArtifactKind.Screenshot, screenshotStream, ct).ConfigureAwait(false);
            bytes += row.SizeBytes;
        }

        // A2a (WP-10-04 finish): persist the captured console messages as the
        // ConsoleLog artifact so the URL-detail artifact loader can surface them
        // (AuditArtifactsController reads this kind). Empty capture writes nothing
        // (baseline-preserving; no artifact row for a silent page).
        if (page.ConsoleMessages.Count > 0)
        {
            using var consoleStream = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(page.ConsoleMessages, JsonOptions));
            ContentArtifactDto row = await _contentStore.PutAsync(request.AuditId, request.UrlId, ContentArtifactKind.ConsoleLog, consoleStream, ct).ConfigureAwait(false);
            bytes += row.SizeBytes;
        }

        return bytes;
    }

    private async Task<UrlRecordDto?> StampCaptureSourceAsync(long urlId, CaptureSource source, CancellationToken ct)
    {
        if (_urlReads is null || _urlWrites is null)
        {
            return null;
        }

        UrlRecordDto? row = await _urlReads.GetByIdAsync(urlId, ct).ConfigureAwait(false);
        if (row is null)
        {
            return null;
        }

        UrlRecordDto updated = row with { CaptureSource = source };

        // A2a (§5.6.3): every RENDERED URL record records the browser product and
        // version used. Raw captures keep the null sentinel (no browser involved).
        if (source is CaptureSource.Rendered or CaptureSource.Both)
        {
            ResolvedBrowser? browser = ResolveBrowserIdentity();
            if (browser is not null)
            {
                updated = updated with
                {
                    RenderBrowserProduct = browser.Product,
                    RenderBrowserVersion = browser.Version,
                };
            }
        }

        await _urlWrites.UpdateAsync(updated, ct).ConfigureAwait(false);
        return updated;
    }

    /// <summary>
    /// A2a: lazily resolves the local browser identity once per coordinator.
    /// Mirrors the rendering pre-flight fallback chain (bundled CfT → user path →
    /// Chrome → Edge); a resolution failure yields null and never blocks capture.
    /// </summary>
    private ResolvedBrowser? ResolveBrowserIdentity()
    {
        if (!_browserResolved)
        {
            _browserResolved = true;
            try
            {
                _resolvedBrowser = BrowserProvisioning.TryResolve();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger?.LogWarning(ex, "Browser identity resolution failed; URL records keep a null browser identity.");
                _resolvedBrowser = null;
            }
        }

        return _resolvedBrowser;
    }

    private async Task<IReadOnlyList<CaptureSnippetOutcome>> RunSnippetsAsync(
        RenderedCaptureRequest request,
        DomDocument? renderedDocument,
        RenderedPage? renderedPage,
        CancellationToken ct,
        UrlRecordDto? urlRow = null)
    {
        if (request.Snippets is not { Count: > 0 } || _snippetExecutor is null)
        {
            return [];
        }

        UrlRecordDto row = urlRow ?? new UrlRecordDto(
            request.UrlId, request.AuditId, request.Url,
            Uri.TryCreate(request.Url, UriKind.Absolute, out var uri) ? uri.Host : string.Empty,
            request.Path, request.Depth, DiscoverySource.Link, CrawlStatusClass.Success,
            FinalStatusCode: 200, RedirectTargetUrl: null, ContentType: "text/html", SizeBytes: request.RawBodyBytes,
            TimingJson: null, RobotsState.Allowed, IndexabilityFlags.None, IsIndexable: true);

        var context = new PageAuditContext(
            request.AuditId, row, request.Configuration, Fetch: null,
            request.RawDocument, renderedDocument, ScopedText: null, CapturedRequests: null);
        return await _snippetExecutor.RunAsync(context, request.Snippets, ct).ConfigureAwait(false);
    }

    private FindingDraft TemplateSwitchFinding(RenderedCaptureRequest request, MaterialChangeFact material, AdaptiveGroupState group)
    {
        var evidence = new
        {
            groupKey = material.GroupKey,
            sampleUrls = group.SampleUrls,
            switchedAtUrl = request.Url,
            titleChanged = material.TitleChanged,
            canonicalChanged = material.CanonicalChanged,
            metaRobotsChanged = material.MetaRobotsChanged,
            hreflangChanged = material.HreflangChanged,
            linkSetChanged = material.LinkSetChanged,
            rawWordCount = material.RawWordCount,
            renderedWordCount = material.RenderedWordCount,
            wordCountChangeFraction = material.WordCountChangeFraction,
            wordCountThreshold = material.WordCountThreshold,
        };
        return new FindingDraft(
            FindingRuleKeys.ContentJavascriptDependentTemplate,
            AuditCategory.Content,
            FindingSeverity.Warning,
            request.UrlId,
            JsonSerializer.Serialize(evidence, JsonOptions),
            RecommendationKey: null);
    }

    private FindingDraft DualStorageWarningFinding(long auditId) =>
        new(
            CaptureRuleKeys.DualStorageWarning,
            AuditCategory.Crawl,
            FindingSeverity.Warning,
            UrlId: null,
            JsonSerializer.Serialize(new
            {
                storedBytes = _dualStoredBytes,
                thresholdBytes = _settings.DualStorageWarningThresholdBytes,
                mode = EnumWireNames.ToWireValue(Mode),
                hardCap = false,
            }, JsonOptions),
            RecommendationKey: null);

    /// <summary>
    /// Adaptive material-change evaluation (§5.6.1): any title, canonical,
    /// meta-robots or hreflang difference, a different link set, or a visible
    /// word-count change above the configured threshold. A zero→nonzero word
    /// count change is always material (script-injected content).
    /// </summary>
    internal static MaterialChangeFact EvaluateMaterialChange(
        DomDocument raw, DomDocument rendered, string url, string groupKey, double threshold)
    {
        bool titleChanged = !string.Equals(
            CaptureDocumentFacts.Title(raw) ?? string.Empty,
            CaptureDocumentFacts.Title(rendered) ?? string.Empty,
            StringComparison.Ordinal);
        bool canonicalChanged = !string.Equals(
            string.Join("\n", CaptureDocumentFacts.Canonicals(raw).OrderBy(h => h, StringComparer.Ordinal)),
            string.Join("\n", CaptureDocumentFacts.Canonicals(rendered).OrderBy(h => h, StringComparer.Ordinal)),
            StringComparison.Ordinal);
        bool metaRobotsChanged = !string.Equals(
            CaptureDocumentFacts.MetaRobotsSignature(raw),
            CaptureDocumentFacts.MetaRobotsSignature(rendered),
            StringComparison.Ordinal);
        bool hreflangChanged = !string.Equals(
            CaptureDocumentFacts.HreflangSignature(raw),
            CaptureDocumentFacts.HreflangSignature(rendered),
            StringComparison.Ordinal);
        bool linkSetChanged = !CaptureDocumentFacts.NormalizedLinkHrefs(raw, url)
            .SetEquals(CaptureDocumentFacts.NormalizedLinkHrefs(rendered, url));

        int rawWords = CaptureDocumentFacts.WordCount(raw);
        int renderedWords = CaptureDocumentFacts.WordCount(rendered);
        double? fraction = rawWords == 0 ? null : Math.Abs(renderedWords - rawWords) / (double)rawWords;
        bool wordMaterial = rawWords == 0 ? renderedWords > 0 : fraction!.Value > threshold;

        bool material = titleChanged || canonicalChanged || metaRobotsChanged || hreflangChanged || linkSetChanged || wordMaterial;
        return new MaterialChangeFact(
            url, groupKey, material, titleChanged, canonicalChanged, metaRobotsChanged, hreflangChanged,
            linkSetChanged, rawWords, renderedWords, fraction, threshold);
    }

    private sealed class AdaptiveGroupState
    {
        public int SampledCount { get; set; }
        public bool Switched { get; set; }
        public List<string> SampleUrls { get; } = [];
    }
}

/// <summary>
/// Default factory composing per-audit coordinators from the locked rendering
/// pool, tolerant parser, content store and URL repositories. Registered as a
/// singleton (see the WP-10-02 wiring handoff); the engine creates one
/// coordinator per audit so adaptive group state lives for exactly one run.
/// <para>
/// WP-10-04 (WP-10-01 handoff §4.1): rendering-dependent audits get a
/// PER-AUDIT pool whose options are composed from the frozen CaptureSettings
/// snapshot via <see cref="RenderingPoolOptions.FromCaptureSettings"/> (pool
/// size + render-wait rules apply to that audit only) and disposed at audit
/// end. Non-JS audits never launch a browser: they share the singleton pool
/// (single-page analyzer + tools path; also serves the rare override-forced
/// render) and own nothing to dispose.
/// </para>
/// </summary>
public sealed class CaptureModeCoordinatorFactory : ICaptureModeCoordinatorFactory
{
    private readonly IRenderingPool _pool;
    private readonly ITolerantDomParser _parser;
    private readonly IContentStore _contentStore;
    private readonly IReadRepository<UrlRecordDto>? _urlReads;
    private readonly IWriteRepository<UrlRecordDto>? _urlWrites;
    private readonly ICaptureSnippetExecutor? _snippetExecutor;
    private readonly ILogger<CaptureModeCoordinatorFactory>? _logger;
    private readonly Func<RenderingPoolOptions, IRenderingPool>? _renderingPoolFactory;
    private readonly IWafChallengeEvaluator? _wafEvaluator;

    /// <summary>Creates the factory. Dependencies arrive via constructor composition.</summary>
    /// <param name="pool">Shared rendering pool (tools path + non-JS fallback).</param>
    /// <param name="parser">Tolerant DOM parser.</param>
    /// <param name="contentStore">Artifact store.</param>
    /// <param name="urlReads">Optional URL read repository.</param>
    /// <param name="urlWrites">Optional URL write repository.</param>
    /// <param name="snippetExecutor">Optional capture-time snippet executor.</param>
    /// <param name="logger">Optional local-only logger.</param>
    /// <param name="renderingPoolFactory">Optional per-audit pool composition seam
    /// (WP-10-04; component tests observe the composed options). Null builds the
    /// real CDP pool over the shared content store + WAF evaluator.</param>
    /// <param name="wafEvaluator">Optional WAF evaluator for the default per-audit pool.</param>
    public CaptureModeCoordinatorFactory(
        IRenderingPool pool,
        ITolerantDomParser parser,
        IContentStore contentStore,
        IReadRepository<UrlRecordDto>? urlReads = null,
        IWriteRepository<UrlRecordDto>? urlWrites = null,
        ICaptureSnippetExecutor? snippetExecutor = null,
        ILogger<CaptureModeCoordinatorFactory>? logger = null,
        Func<RenderingPoolOptions, IRenderingPool>? renderingPoolFactory = null,
        IWafChallengeEvaluator? wafEvaluator = null)
    {
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(parser);
        ArgumentNullException.ThrowIfNull(contentStore);
        _pool = pool;
        _parser = parser;
        _contentStore = contentStore;
        _urlReads = urlReads;
        _urlWrites = urlWrites;
        _snippetExecutor = snippetExecutor;
        _logger = logger;
        _renderingPoolFactory = renderingPoolFactory;
        _wafEvaluator = wafEvaluator;
    }

    /// <inheritdoc />
    public ICaptureModeCoordinator Create(CrawlConfigurationDto configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        CaptureMode mode = configuration.CaptureMode ?? CaptureMode.NonJs;

        // Non-JS audits never launch a browser: no per-audit pool is built and
        // the shared singleton is passed through unowned (an explicit rendered
        // pattern override still renders through it, §5.6.1 override semantics).
        if (mode == CaptureMode.NonJs)
        {
            return new CaptureModeCoordinator(
                mode,
                configuration.CaptureSettings,
                _pool,
                _parser,
                _contentStore,
                _urlReads,
                _urlWrites,
                _snippetExecutor,
                _logger,
                ownsPool: false);
        }

        // WP-10-01 handoff §4.1: per-audit options from the frozen snapshot.
        RenderingPoolOptions options = RenderingPoolOptions.FromCaptureSettings(configuration.CaptureSettings);
        IRenderingPool auditPool = _renderingPoolFactory is not null
            ? _renderingPoolFactory(options)
            : new HeadlessRenderingPool(options, contentStore: _contentStore, wafEvaluator: _wafEvaluator);
        return new CaptureModeCoordinator(
            mode,
            configuration.CaptureSettings,
            auditPool,
            _parser,
            _contentStore,
            _urlReads,
            _urlWrites,
            _snippetExecutor,
            _logger,
            ownsPool: true);
    }
}
