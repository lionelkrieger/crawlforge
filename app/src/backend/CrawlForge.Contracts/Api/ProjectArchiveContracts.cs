namespace CrawlForge.Contracts.Api;

/// <summary>Identifies the new local project and reports the rows imported from a portable archive.</summary>
public sealed record ProjectArchiveImportWire(string ProjectId, int AuditsImported, int UrlsImported);
