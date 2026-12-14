using System.Text.Json;
using System.Text.Json.Nodes;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;
using CrawlForge.Audit.Scoping;
using CrawlForge.Crawler.Canonicalization;
using Microsoft.AspNetCore.Mvc;

namespace CrawlForge.Api.Controllers;

/// <summary>
/// Audit-configuration CRUD (FS-CRAWL-001 §10.2): list/create under a project,
/// item read/update/delete. Configuration fields compile the §5.1 surface
/// (seeds, limits, AIMD, rendering, robots) plus additive extension settings.
/// The enabledCategories convention (Scoring README) is written into the audit
/// snapshot at audit start, not here.
/// </summary>
[Route("api")]
public sealed class ConfigurationsController : ApiControllerBase
{
    private static readonly string[] SortFields = ["id", "name", "createdAt", "updatedAt"];

    private readonly IReadRepository<ProjectDto> _projects;
    private readonly IReadRepository<CrawlConfigurationDto> _reads;
    private readonly IWriteRepository<CrawlConfigurationDto> _writes;
    private readonly IReadRepository<ContentScopeProfileDto> _profiles;

    /// <summary>Creates the controller.</summary>
    /// <param name="projects">Project read repository (parent existence checks).</param>
    /// <param name="reads">Configuration read repository.</param>
    /// <param name="writes">Configuration write repository.</param>
    /// <param name="profiles">Content-scope profile read repository.</param>
    public ConfigurationsController(
        IReadRepository<ProjectDto> projects,
        IReadRepository<CrawlConfigurationDto> reads,
        IWriteRepository<CrawlConfigurationDto> writes,
        IReadRepository<ContentScopeProfileDto> profiles)
    {
        _projects = projects;
        _reads = reads;
        _writes = writes;
        _profiles = profiles;
    }

    /// <summary>Lists a project's configurations.</summary>
    /// <param name="id">Project identifier.</param>
    /// <param name="offset">Page offset.</param>
    /// <param name="limit">Page size.</param>
    /// <param name="sort">Optional sort field.</param>
    /// <param name="order">Sort direction: asc or desc.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Paged configuration summaries.</returns>
    [HttpGet("projects/{id:long}/configurations")]
    public async Task<ObjectResult> ListConfigurationsAsync(
        long id,
        [FromQuery] int offset = 0,
        [FromQuery] int limit = 50,
        [FromQuery] string? sort = null,
        [FromQuery] string? order = null,
        CancellationToken cancellationToken = default)
    {
        var project = await _projects.GetByIdAsync(id, cancellationToken);
        if (project is null || project.IsDeleted)
        {
            return NotFoundError($"Project {id} does not exist.");
        }

        if (!TryBindSort(sort, order, SortFields, out var sortBy, out var descending, out var sortError))
        {
            return ValidationError(sortError!);
        }

        var query = BindListQuery(offset, limit, sortBy, descending, new Dictionary<string, string> { ["projectId"] = id.ToString() });
        var page = await _reads.ListAsync(query, cancellationToken);
        var summaries = page.Items.Select(ProjectWireMapper.ToConfigurationSummary).ToList();
        return OkEnvelope(summaries, PaginationOf(page));
    }

    /// <summary>Creates a configuration under a project.</summary>
    /// <param name="id">Project identifier.</param>
    /// <param name="request">Creation payload.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The created configuration.</returns>
    [HttpPost("projects/{id:long}/configurations")]
    public async Task<ObjectResult> CreateConfigurationAsync(long id, [FromBody] ConfigurationCreateRequest request, CancellationToken cancellationToken)
    {
        var project = await _projects.GetByIdAsync(id, cancellationToken);
        if (project is null || project.IsDeleted)
        {
            return NotFoundError($"Project {id} does not exist.");
        }

        var validation = ValidateCreate(request);
        if (validation is not null)
        {
            return validation;
        }

        var now = DateTimeOffset.UtcNow;
        var behavior = BuildBehavior(
            request.Description,
            request.RespectRobotsTxt ?? true,
            request.VirtualRobotsTxt,
            request.Limits?.MaxResponseBytes,
            request.Rendering);

        // WP-09-06 (WP-09-07 §3): additive editor document merged into ScopeRulesJson.
        MergeScopeRules(behavior, request.ScopeRules, request.RespectRobotsTxt);
        if (!TryNormalizeCategories(request.EnabledCategories, out var categories, out var categoryError))
        {
            return ValidationError(categoryError!, [new ApiFieldError("enabledCategories", categoryError!)]);
        }

        if (request.EnabledCategories is not null)
        {
            ApplyEnabledCategories(behavior, categories);
        }

        // WP-12-A1 (D-041/CR-032): robots policy + sitemap seeds in the SAME
        // existing behavior document (no schema migration). Absent fields
        // preserve the document/engine defaults.
        if (ApplyCrawlInputMembers(behavior, request.RobotsPolicy, request.SitemapSeeds) is { } crawlInputError)
        {
            return crawlInputError;
        }

        if (ValidateScopeDocument(behavior) is { } scopeError)
        {
            return scopeError;
        }
        var limits = request.Limits is null
            ? null
            : new CrawlLimitOverrides(request.Limits.MaxUrls, request.Limits.MaxDepth, request.Limits.MaxDurationSeconds);

        var configuration = new CrawlConfigurationDto(
            0,
            id,
            request.Name.Trim(),
            JsonSerializer.Serialize(request.StartUrls),
            behavior.ToJsonString(),
            request.Limits?.MaxDepth,
            limits,
            request.Rendering?.Enabled == true ? RenderMode.Auto : RenderMode.None,
            ProjectWireMapper.SerializeAimd(request.Aimd ?? ProjectWireMapper.DefaultAimd),
            null,
            null,
            null,
            null,
            now,
            now);
        configuration = ProjectWireMapper.ApplyExtensions(configuration, request.ContentScope, request.Rewrite, request.Consent, request.ZoneWeights,
            request.CaptureMode, request.CaptureSettings, request.RedirectChecks, request.HashRouteMode, request.ClickDiscovery);
        // WP-12-18 (D-053, WP-12-06 §3.4): reject invalid content-scope
        // selectors at configuration time, before anything is persisted
        // (FS-CRAWL-002 §4.2).
        try
        {
            ContentScopeValidator.Validate(configuration.ContentScope);
        }
        catch (ContentScopeValidationException ex)
        {
            return ValidationError(
                "Content scope contains invalid selectors.",
                ex.EntryErrors.Select(error => new ApiFieldError("contentScope", error)).ToArray());
        }
        // WP-12-18 (D-055): the opaque custom-definition document rides the
        // existing CustomExtractionRulesJson carrier (no migration). Non-null
        // replaces; empty string clears.
        if (request.CustomExtraction is not null)
        {
            configuration = configuration with { CustomExtractionRulesJson = request.CustomExtraction };
        }

        var created = await _writes.CreateAsync(configuration, cancellationToken);
        return CreatedEnvelope(ProjectWireMapper.ToConfiguration(created, await LoadProfilesAsync(id, cancellationToken)));
    }

    /// <summary>Reads one configuration.</summary>
    /// <param name="id">Configuration identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The configuration record.</returns>
    [HttpGet("configurations/{id:long}")]
    public async Task<ObjectResult> GetConfigurationAsync(long id, CancellationToken cancellationToken)
    {
        var configuration = await _reads.GetByIdAsync(id, cancellationToken);
        if (configuration is null)
        {
            return NotFoundError($"Configuration {id} does not exist.");
        }

        return OkEnvelope(ProjectWireMapper.ToConfiguration(configuration, await LoadProfilesAsync(configuration.ProjectId, cancellationToken)));
    }

    /// <summary>Updates any subset of configuration fields.</summary>
    /// <param name="id">Configuration identifier.</param>
    /// <param name="request">Subset payload.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The updated configuration.</returns>
    [HttpPut("configurations/{id:long}")]
    public async Task<ObjectResult> UpdateConfigurationAsync(long id, [FromBody] ConfigurationUpdateRequest request, CancellationToken cancellationToken)
    {
        var configuration = await _reads.GetByIdAsync(id, cancellationToken);
        if (configuration is null)
        {
            return NotFoundError($"Configuration {id} does not exist.");
        }

        if (request.Name is not null)
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return ValidationError("The configuration name must not be empty.", [new ApiFieldError("name", "Must not be empty.")]);
            }

            configuration = configuration with { Name = request.Name.Trim() };
        }

        if (request.StartUrls is not null)
        {
            var urlError = ValidateStartUrls(request.StartUrls);
            if (urlError is not null)
            {
                return urlError;
            }

            configuration = configuration with { SeedsJson = JsonSerializer.Serialize(request.StartUrls) };
        }

        var behavior = ProjectWireMapper.ParseObject(configuration.ScopeRulesJson);

        // WP-09-06 (WP-09-07 §3): shallow top-level merge FIRST; the explicit
        // request-field deltas below win over any behavior keys in the document.
        MergeScopeRules(behavior, request.ScopeRules, request.RespectRobotsTxt);
        if (!TryNormalizeCategories(request.EnabledCategories, out var categories, out var categoryError))
        {
            return ValidationError(categoryError!, [new ApiFieldError("enabledCategories", categoryError!)]);
        }

        if (request.Description is not null)
        {
            if (request.Description.Length == 0)
            {
                behavior.Remove("description");
            }
            else
            {
                behavior["description"] = request.Description;
            }
        }

        if (request.RespectRobotsTxt is not null)
        {
            behavior["respectRobotsTxt"] = request.RespectRobotsTxt;
        }

        if (request.VirtualRobotsTxt is not null)
        {
            if (request.VirtualRobotsTxt.Length == 0)
            {
                behavior.Remove("virtualRobotsTxt");
            }
            else
            {
                behavior["virtualRobotsTxt"] = request.VirtualRobotsTxt;
            }
        }

        if (request.Limits is not null)
        {
            var limitsError = ValidateLimits(request.Limits);
            if (limitsError is not null)
            {
                return limitsError;
            }

            configuration = configuration with
            {
                LimitOverrides = new CrawlLimitOverrides(request.Limits.MaxUrls, request.Limits.MaxDepth, request.Limits.MaxDurationSeconds),
                Depth = request.Limits.MaxDepth,
            };
            if (request.Limits.MaxResponseBytes is null)
            {
                behavior.Remove("maxResponseBytes");
            }
            else
            {
                behavior["maxResponseBytes"] = request.Limits.MaxResponseBytes;
            }
        }

        if (request.Aimd is not null)
        {
            var aimdError = ValidateAimd(request.Aimd);
            if (aimdError is not null)
            {
                return aimdError;
            }

            configuration = configuration with { PolitenessJson = ProjectWireMapper.SerializeAimd(request.Aimd) };
        }

        if (request.Rendering is not null)
        {
            configuration = configuration with { RenderingMode = request.Rendering.Enabled ? RenderMode.Auto : RenderMode.None };
            behavior["rendering"] = new JsonObject
            {
                ["deviceProfile"] = request.Rendering.DeviceProfile,
                ["infiniteScroll"] = request.Rendering.InfiniteScroll,
                ["captureConsole"] = request.Rendering.CaptureConsole,
            };
        }

        if (request.EnabledCategories is not null)
        {
            // Non-null replaces the persisted set; empty array = all enabled.
            ApplyEnabledCategories(behavior, categories);
        }

        // WP-12-A1 (D-041/CR-032): robots policy + sitemap seeds in the SAME
        // existing behavior document (no schema migration). Null/omitted
        // fields preserve the persisted members.
        if (ApplyCrawlInputMembers(behavior, request.RobotsPolicy, request.SitemapSeeds) is { } crawlInputError)
        {
            return crawlInputError;
        }

        if (ValidateScopeDocument(behavior) is { } scopeError)
        {
            return scopeError;
        }

        configuration = configuration with { ScopeRulesJson = behavior.ToJsonString(), UpdatedAt = DateTimeOffset.UtcNow };

        // WP-10-A1 (D-021): capture-mode subset fields (null = unchanged).
        if (ValidateCaptureFields(request.CaptureMode, request.CaptureSettings) is { } captureError)
        {
            return captureError;
        }

        // WP-11-A1 (D-028 R4): click-discovery carrier (null = unchanged).
        if (ValidateClickDiscovery(request.ClickDiscovery) is { } clickError)
        {
            return clickError;
        }

        // WP-11-A2 (D-029): consent-state definitions (null = unchanged).
        if (ValidateConsentStates(request.Consent?.ConsentStates) is { Count: > 0 } consentErrors)
        {
            return ValidationError("One or more consent-state settings are invalid.", consentErrors);
        }

        configuration = ProjectWireMapper.ApplyExtensions(configuration, request.ContentScope, request.Rewrite, request.Consent, request.ZoneWeights,
            request.CaptureMode, request.CaptureSettings, request.RedirectChecks, request.HashRouteMode, request.ClickDiscovery);
        // WP-12-18 (D-053, WP-12-06 §3.4): configuration-time content-scope
        // validation (uniform validation error, nothing persisted on failure).
        try
        {
            ContentScopeValidator.Validate(configuration.ContentScope);
        }
        catch (ContentScopeValidationException ex)
        {
            return ValidationError(
                "Content scope contains invalid selectors.",
                ex.EntryErrors.Select(error => new ApiFieldError("contentScope", error)).ToArray());
        }
        // WP-12-18 (D-055): non-null replaces the persisted custom document;
        // null/omitted leaves it unchanged.
        if (request.CustomExtraction is not null)
        {
            configuration = configuration with { CustomExtractionRulesJson = request.CustomExtraction };
        }

        var updated = await _writes.UpdateAsync(configuration, cancellationToken);
        return OkEnvelope(ProjectWireMapper.ToConfiguration(updated, await LoadProfilesAsync(updated.ProjectId, cancellationToken)));
    }

    /// <summary>Deletes a configuration.</summary>
    /// <param name="id">Configuration identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Deletion confirmation.</returns>
    [HttpDelete("configurations/{id:long}")]
    public async Task<ObjectResult> DeleteConfigurationAsync(long id, CancellationToken cancellationToken)
    {
        var configuration = await _reads.GetByIdAsync(id, cancellationToken);
        if (configuration is null)
        {
            return NotFoundError($"Configuration {id} does not exist.");
        }

        await _writes.DeleteAsync(id, cancellationToken);
        return OkEnvelope(new DeletionConfirmationWire(id.ToString(), true));
    }

    private ObjectResult? ValidateCreate(ConfigurationCreateRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return ValidationError("The configuration name is required.", [new ApiFieldError("name", "Must not be empty.")]);
        }

        var urlError = ValidateStartUrls(request.StartUrls);
        if (urlError is not null)
        {
            return urlError;
        }

        if (request.Limits is not null)
        {
            var limitsError = ValidateLimits(request.Limits);
            if (limitsError is not null)
            {
                return limitsError;
            }
        }

        if (request.Aimd is not null)
        {
            var aimdError = ValidateAimd(request.Aimd);
            if (aimdError is not null)
            {
                return aimdError;
            }
        }

        if (ValidateCaptureFields(request.CaptureMode, request.CaptureSettings) is { } captureError)
        {
            return captureError;
        }

        if (ValidateClickDiscovery(request.ClickDiscovery) is { } clickError)
        {
            return clickError;
        }

        // WP-11-A2 (D-029): consent-state definitions (§14.2.1).
        if (ValidateConsentStates(request.Consent?.ConsentStates) is { Count: > 0 } consentErrors)
        {
            return ValidationError("One or more consent-state settings are invalid.", consentErrors);
        }

        return null;
    }

    /// <summary>
    /// WP-11-A1 (D-028 R4): validates the additive click-discovery carrier (§5.6.4).
    /// The per-page budget must be positive when provided; safety-exclusion entries
    /// must be non-empty. Null/absent = not configured (no validation).
    /// </summary>
    private ObjectResult? ValidateClickDiscovery(ClickDiscoverySettingsWire? clickDiscovery)
    {
        if (clickDiscovery is null)
        {
            return null;
        }

        var fieldErrors = new List<ApiFieldError>();
        if (clickDiscovery.PerPageClickBudget is < 1)
        {
            fieldErrors.Add(new ApiFieldError("clickDiscovery.perPageClickBudget", "Must be at least 1."));
        }

        if (clickDiscovery.SafetyExclusions is not null)
        {
            for (var index = 0; index < clickDiscovery.SafetyExclusions.Count; index++)
            {
                if (string.IsNullOrWhiteSpace(clickDiscovery.SafetyExclusions[index]))
                {
                    fieldErrors.Add(new ApiFieldError($"clickDiscovery.safetyExclusions[{index}]", "Must not be empty."));
                }
            }
        }

        return fieldErrors.Count > 0
            ? ValidationError("One or more click-discovery settings are invalid.", fieldErrors)
            : null;
    }

    /// <summary>
    /// WP-10-A1 (D-021): validates the additive capture fields. The mode token
    /// must be a locked wire value; settings knobs must be sane positive values
    /// (no hard caps beyond the spec's own — exclusion #8); pattern overrides
    /// need a non-empty pattern and a locked pattern-capture token.
    /// </summary>
    private ObjectResult? ValidateCaptureFields(string? captureMode, CaptureSettingsWire? captureSettings)
    {
        if (!ProjectWireMapper.TryParseCaptureMode(captureMode, out _))
        {
            return ValidationError("Unknown capture mode.", [new ApiFieldError("captureMode", "Must be one of: non-js, js, dual, adaptive.")]);
        }

        if (captureSettings is null)
        {
            return null;
        }

        var fieldErrors = new List<ApiFieldError>();
        if (captureSettings.AdaptiveSampleSizePerGroup is < 1)
        {
            fieldErrors.Add(new ApiFieldError("captureSettings.adaptiveSampleSizePerGroup", "Must be at least 1."));
        }

        if (captureSettings.MaterialChangeWordCountThreshold is < 0 or > 1)
        {
            fieldErrors.Add(new ApiFieldError("captureSettings.materialChangeWordCountThreshold", "Must be a fraction between 0 and 1."));
        }

        if (captureSettings.DualStorageWarningThresholdBytes is < 0)
        {
            fieldErrors.Add(new ApiFieldError("captureSettings.dualStorageWarningThresholdBytes", "Must not be negative."));
        }

        if (captureSettings.RenderWaitQuietMs is < 0)
        {
            fieldErrors.Add(new ApiFieldError("captureSettings.renderWaitQuietMs", "Must not be negative."));
        }

        if (captureSettings.RenderWaitHardCapMs is < 1)
        {
            fieldErrors.Add(new ApiFieldError("captureSettings.renderWaitHardCapMs", "Must be at least 1 ms."));
        }

        if (captureSettings.RenderingPoolSize is < 1)
        {
            fieldErrors.Add(new ApiFieldError("captureSettings.renderingPoolSize", "Must be at least 1."));
        }

        if (captureSettings.PatternOverrides is not null)
        {
            for (var index = 0; index < captureSettings.PatternOverrides.Count; index++)
            {
                var patternOverride = captureSettings.PatternOverrides[index];
                if (string.IsNullOrWhiteSpace(patternOverride.Pattern))
                {
                    fieldErrors.Add(new ApiFieldError($"captureSettings.patternOverrides[{index}].pattern", "Must not be empty."));
                }

                if (!EnumWireNames.TryParse<PatternCaptureMode>(patternOverride.Capture, out _))
                {
                    fieldErrors.Add(new ApiFieldError($"captureSettings.patternOverrides[{index}].capture", "Must be one of: rendered, non-rendered."));
                }
            }
        }

        return fieldErrors.Count > 0
            ? ValidationError("One or more capture settings are invalid.", fieldErrors)
            : null;
    }

    private ObjectResult? ValidateStartUrls(IReadOnlyList<string>? startUrls)
    {
        if (startUrls is null || startUrls.Count == 0)
        {
            return ValidationError("At least one seed URL is required.", [new ApiFieldError("startUrls", "Must contain at least one URL.")]);
        }

        var fieldErrors = new List<ApiFieldError>();
        for (var index = 0; index < startUrls.Count; index++)
        {
            if (!Uri.TryCreate(startUrls[index], UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            {
                fieldErrors.Add(new ApiFieldError($"startUrls[{index}]", "Must be an absolute http or https URL."));
            }
        }

        return fieldErrors.Count > 0
            ? ValidationError("One or more seed URLs are invalid.", fieldErrors)
            : null;
    }

    private ObjectResult? ValidateLimits(CrawlLimitsWire limits)
    {
        var fieldErrors = new List<ApiFieldError>();
        if (limits.MaxUrls is < 1)
        {
            fieldErrors.Add(new ApiFieldError("limits.maxUrls", "Must be positive or null."));
        }

        if (limits.MaxDepth is < 0)
        {
            fieldErrors.Add(new ApiFieldError("limits.maxDepth", "Must be non-negative or null."));
        }

        if (limits.MaxDurationSeconds is < 1)
        {
            fieldErrors.Add(new ApiFieldError("limits.maxDurationSeconds", "Must be positive or null."));
        }

        if (limits.MaxResponseBytes is < 1)
        {
            fieldErrors.Add(new ApiFieldError("limits.maxResponseBytes", "Must be positive or null."));
        }

        return fieldErrors.Count > 0
            ? ValidationError("One or more crawl limits are invalid.", fieldErrors)
            : null;
    }

    private ObjectResult? ValidateAimd(AimdSettingsWire aimd)
    {
        var fieldErrors = new List<ApiFieldError>();
        if (aimd.InitialRateR0 <= 0)
        {
            fieldErrors.Add(new ApiFieldError("aimd.initialRateR0", "Must be positive."));
        }

        if (aimd.Alpha <= 0)
        {
            fieldErrors.Add(new ApiFieldError("aimd.alpha", "Must be positive."));
        }

        if (aimd.Beta is <= 0 or >= 1)
        {
            fieldErrors.Add(new ApiFieldError("aimd.beta", "Must be in (0, 1)."));
        }

        if (aimd.Kappa < 1)
        {
            fieldErrors.Add(new ApiFieldError("aimd.kappa", "Must be at least 1."));
        }

        if (aimd.EwmaTtfbWeight is <= 0 or > 1)
        {
            fieldErrors.Add(new ApiFieldError("aimd.ewmaTtfbWeight", "Must be in (0, 1]."));
        }

        return fieldErrors.Count > 0
            ? ValidationError("One or more AIMD parameters are invalid.", fieldErrors)
            : null;
    }

    private static JsonObject BuildBehavior(string? description, bool respectRobotsTxt, string? virtualRobotsTxt, long? maxResponseBytes, RenderingSettingsWire? rendering)
    {
        var behavior = new JsonObject
        {
            ["respectRobotsTxt"] = respectRobotsTxt,
        };
        if (description is not null)
        {
            behavior["description"] = description;
        }

        if (virtualRobotsTxt is not null)
        {
            behavior["virtualRobotsTxt"] = virtualRobotsTxt;
        }

        if (maxResponseBytes is not null)
        {
            behavior["maxResponseBytes"] = maxResponseBytes;
        }

        if (rendering is not null)
        {
            behavior["rendering"] = new JsonObject
            {
                ["deviceProfile"] = rendering.DeviceProfile,
                ["infiniteScroll"] = rendering.InfiniteScroll,
                ["captureConsole"] = rendering.CaptureConsole,
            };
        }

        return behavior;
    }

    /// <summary>Behavior keys owned by the explicit request fields (WP-09-07 §3 preservation rule).</summary>
    private static readonly string[] BehaviorKeys = ["description", "respectRobotsTxt", "virtualRobotsTxt", "maxResponseBytes", "rendering"];

    /// <summary>
    /// Shallow top-level merge of the additive editor document into the behavior
    /// object. Editor sections (canonicalization/scope/directives/resources/cookieJar/
    /// userAgent/userAgentComparison/headers/cookies) are copied verbatim; behavior
    /// keys stay owned by the explicit request fields — except respectRobotsTxt,
    /// which falls back to the document when the request omitted the flag.
    /// </summary>
    private static void MergeScopeRules(JsonObject behavior, JsonElement? scopeRules, bool? respectRobotsTxtExplicit)
    {
        if (scopeRules is not { ValueKind: JsonValueKind.Object } document)
        {
            return;
        }

        foreach (var property in document.EnumerateObject())
        {
            if (BehaviorKeys.Contains(property.Name))
            {
                if (property.Name == "respectRobotsTxt" && respectRobotsTxtExplicit is null)
                {
                    behavior[property.Name] = JsonNode.Parse(property.Value.GetRawText());
                }

                continue;
            }

            behavior[property.Name] = JsonNode.Parse(property.Value.GetRawText());
        }
    }

    /// <summary>
    /// Normalizes additive enabledCategories to canonical PascalCase AuditCategory
    /// names (case-insensitive parse, deduplicated). Null/empty = all enabled (null).
    /// Unknown names are validation errors at configuration time.
    /// </summary>
    private static bool TryNormalizeCategories(IReadOnlyList<string>? names, out IReadOnlyList<string>? normalized, out string? error)
    {
        normalized = null;
        error = null;
        if (names is null || names.Count == 0)
        {
            return true;
        }

        var list = new List<string>(names.Count);
        foreach (var name in names)
        {
            if (!Enum.TryParse<AuditCategory>(name, ignoreCase: true, out var category))
            {
                error = $"Unknown analysis category '{name}'.";
                return false;
            }

            var canonical = category.ToString();
            if (!list.Contains(canonical))
            {
                list.Add(canonical);
            }
        }

        normalized = list;
        return true;
    }

    /// <summary>Writes (or clears, for null = all) the enabledCategories document member.</summary>
    private static void ApplyEnabledCategories(JsonObject behavior, IReadOnlyList<string>? normalized)
    {
        if (normalized is null)
        {
            behavior.Remove("enabledCategories");
            return;
        }

        behavior["enabledCategories"] = new JsonArray(normalized.Select(name => (JsonNode)name).ToArray());
    }

    /// <summary>
    /// WP-12-A1 (D-041/CR-032): persists the unreachable-robots policy and sitemap
    /// seeds into the EXISTING behavior document (<c>ScopeRulesJson</c>) — additive
    /// members, no new column. Explicit request fields win over document members;
    /// an absent field preserves whatever the document carried. The merged result
    /// is validated so a malformed document value is a configuration-time error.
    /// </summary>
    private ObjectResult? ApplyCrawlInputMembers(JsonObject behavior, string? robotsPolicy, IReadOnlyList<string>? sitemapSeeds)
    {
        if (!ProjectWireMapper.TryParseRobotsPolicy(robotsPolicy, out var parsedPolicy))
        {
            return ValidationError("The robots policy is invalid.", [new ApiFieldError("robotsPolicy", "Use 'crawl-and-flag' or 'skip-host'.")]);
        }

        if (parsedPolicy is not null)
        {
            ProjectWireMapper.ApplyRobotsPolicy(behavior, parsedPolicy.Value);
        }

        if (sitemapSeeds is not null)
        {
            var seedErrors = ValidateSitemapSeeds(sitemapSeeds, "sitemapSeeds");
            if (seedErrors.Count > 0)
            {
                return ValidationError("One or more sitemap seeds are invalid.", seedErrors);
            }

            ProjectWireMapper.ApplySitemapSeeds(behavior, sitemapSeeds);
        }

        return ValidateCrawlInputDocument(behavior);
    }

    /// <summary>Validates the merged robots-policy and sitemap-seeds members.</summary>
    private ObjectResult? ValidateCrawlInputDocument(JsonObject behavior)
    {
        var fieldErrors = new List<ApiFieldError>();
        if (behavior[CrawlBehaviourDocument.RobotsPolicy] is { } policyNode)
        {
            var token = policyNode is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
            if (!ProjectWireMapper.TryParseRobotsPolicy(token, out _))
            {
                fieldErrors.Add(new ApiFieldError("robotsPolicy", "Use 'crawl-and-flag' or 'skip-host'."));
            }
        }

        if (behavior[CrawlBehaviourDocument.SitemapSeeds] is { } seedsNode)
        {
            if (seedsNode is not JsonArray array)
            {
                fieldErrors.Add(new ApiFieldError("sitemapSeeds", "Must be an array of absolute http(s) URLs."));
            }
            else
            {
                var values = new List<string>(array.Count);
                for (var index = 0; index < array.Count; index++)
                {
                    values.Add(array[index] is JsonValue value && value.TryGetValue<string>(out var seed)
                        ? seed
                        : string.Empty);
                }

                fieldErrors.AddRange(ValidateSitemapSeeds(values, "sitemapSeeds"));
            }
        }

        return fieldErrors.Count > 0
            ? ValidationError("One or more crawl-input members are invalid.", fieldErrors)
            : null;
    }

    /// <summary>Per-entry sitemap seed validation (absolute http/https URLs).</summary>
    private static List<ApiFieldError> ValidateSitemapSeeds(IReadOnlyList<string> seeds, string field)
    {
        var fieldErrors = new List<ApiFieldError>();
        for (var index = 0; index < seeds.Count; index++)
        {
            if (!Uri.TryCreate(seeds[index], UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            {
                fieldErrors.Add(new ApiFieldError($"{field}[{index}]", "Must be an absolute http or https URL."));
            }
        }

        return fieldErrors;
    }

    /// <summary>
    /// Validates the merged crawl-scope document with the total/tolerant parser;
    /// hard errors (invalid regexes, out-of-range sample sizes) become a
    /// validation envelope under <c>scopeRules</c> (WP-09-07 §3).
    /// </summary>
    private ObjectResult? ValidateScopeDocument(JsonObject behavior)
    {
        var errors = CrawlScopeConfigParser.Parse(behavior.ToJsonString()).Errors;
        return errors.Count == 0
            ? null
            : ValidationError("Invalid crawl scope configuration.", [new ApiFieldError("scopeRules", string.Join(" ", errors))]);
    }

    private async Task<IReadOnlyList<ContentScopeProfileWire>?> LoadProfilesAsync(long projectId, CancellationToken cancellationToken)
    {
        var page = await _profiles.ListAsync(new ListQuery(0, MaxPageSize, new Dictionary<string, string> { ["projectId"] = projectId.ToString() }), cancellationToken);
        if (page.Items.Count == 0)
        {
            return null;
        }

        return page.Items
            .Select(p => new ContentScopeProfileWire(
                p.Id.ToString(),
                p.Name,
                ProjectWireMapper.ParseStringList(p.IncludeSelectorsJson),
                ProjectWireMapper.ParseStringList(p.ExcludeSelectorsJson)))
            .ToList();
    }
}
