namespace CrawlForge.Contracts.Api;

/// <summary>Bounded dataLayer evidence attributed to a single audited URL.</summary>
public sealed record AnalyticsDataLayerWire(string UrlId, string Url, string Source, bool Truncated, IReadOnlyList<AnalyticsDataLayerEventWire> Events);

/// <summary>One observed dataLayer entry, with a bounded excerpt where available.</summary>
public sealed record AnalyticsDataLayerEventWire(int Sequence, string? Event, string Excerpt, bool WellFormed);
