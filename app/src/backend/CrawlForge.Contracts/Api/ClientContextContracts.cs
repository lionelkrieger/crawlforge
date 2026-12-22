namespace CrawlForge.Contracts.Api;

/// <summary>Local client defaults or project overrides. Null means inherit; an empty list is an explicit override.</summary>
public sealed record ClientContextValues(
    IReadOnlyList<string>? Ga4MeasurementIds = null,
    IReadOnlyList<string>? GtmContainerIds = null,
    string? ConsentPlatform = null,
    IReadOnlyList<string>? BrandNameVariants = null,
    string? TargetLocale = null,
    string? TargetLanguage = null,
    string? ReportClientName = null,
    string? ReportLogoFile = null)
{
    /// <summary>Applies project-local fields without changing the shared settings.</summary>
    public ClientContextValues ApplyOverrides(ClientContextValues overrides) => new(
        overrides.Ga4MeasurementIds ?? Ga4MeasurementIds,
        overrides.GtmContainerIds ?? GtmContainerIds,
        overrides.ConsentPlatform ?? ConsentPlatform,
        overrides.BrandNameVariants ?? BrandNameVariants,
        overrides.TargetLocale ?? TargetLocale,
        overrides.TargetLanguage ?? TargetLanguage,
        overrides.ReportClientName ?? ReportClientName,
        overrides.ReportLogoFile ?? ReportLogoFile);
}

/// <summary>A reusable client and its defaults.</summary>
public sealed record ClientContextWire(string Id, string Name, ClientContextValues Defaults);

/// <summary>Full replacement of a client's display name and defaults.</summary>
public sealed record ClientContextWriteRequest(string Name, ClientContextValues? Defaults = null);

/// <summary>Optional shared client link, project-local values, and the resulting effective fields.</summary>
public sealed record ProjectClientContextWire(string ProjectId, string? ClientContextId, ClientContextValues Overrides, ClientContextValues Effective);

/// <summary>Full replacement of the association and project overrides.</summary>
public sealed record ProjectClientContextWriteRequest(string? ClientContextId = null, ClientContextValues? Overrides = null);
