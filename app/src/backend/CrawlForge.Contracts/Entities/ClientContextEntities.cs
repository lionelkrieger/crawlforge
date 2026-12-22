namespace CrawlForge.Contracts.Entities;

/// <summary>A local, reusable set of client defaults associated with zero or more projects.</summary>
public sealed record ClientContextDto(long Id, string Name, string DefaultsJson);

/// <summary>Optional client association and overrides owned by exactly one project.</summary>
public sealed record ProjectClientContextDto(long Id, long ProjectId, long? ClientContextId, string OverridesJson);
