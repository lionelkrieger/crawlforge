using CrawlForge.Contracts.Crawl;

namespace CrawlForge.Intelligence.Geo;

/// <summary>
/// Robots.txt resolution state for one host, as read from persisted audit data
/// (FS-CRAWL-001 §4.4.1): either a parsed document, or an explicit
/// <see cref="Unreachable"/> state carrying the status/error and the observed
/// time. An unreachable host is never represented as a permissive empty
/// document, so the governance matrix can report the first-class
/// <c>unreachable</c> verdict instead of predicting per-bot allow/deny.
/// </summary>
/// <param name="Document">Parsed robots document (empty when unreachable).</param>
/// <param name="Unreachable">True when robots.txt could not be fetched.</param>
/// <param name="StatusCode">HTTP status observed for /robots.txt, when any.</param>
/// <param name="Error">Transport error or block reason, when any.</param>
/// <param name="ObservedAt">When the unreachable state was observed (audit timestamp proxy).</param>
internal sealed record RobotsResolution(
    RobotsDocument Document,
    bool Unreachable,
    int? StatusCode,
    string? Error,
    DateTimeOffset? ObservedAt);
