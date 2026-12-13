using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Crawler.Politeness;

/// <summary>
/// Classification of one robots.txt fetch attempt (FS-CRAWL-001 §4.4.1,
/// CR-032/D-041): a 200 yields the parsed document, 4xx except 429 means the
/// host has no robots.txt (no restrictions), and 5xx, 429, and network errors
/// mean the document is <see cref="Unreachable"/>.
/// </summary>
public enum RobotsFetchStatus
{
    /// <summary>The host served a robots.txt document (HTTP 200).</summary>
    Fetched = 0,

    /// <summary>The host has no robots.txt (4xx except 429): no restrictions.</summary>
    Absent = 1,

    /// <summary>The document could not be fetched (5xx, 429, or a network error).</summary>
    Unreachable = 2,
}

/// <summary>
/// Outcome of resolving one host's robots document (§4.4.1). An unreachable
/// host is never represented by a permissive empty document: the outcome
/// carries the status code or error and the first-unreachable timestamp, and
/// the last-good document from an earlier audit of the same project when one
/// was fetched within <see cref="RobotsLastGoodPolicy.MaxAge"/>.
/// </summary>
/// <param name="Host">Normalized host the outcome belongs to.</param>
/// <param name="Status">Outcome classification.</param>
/// <param name="Document">The effective document (empty when unreachable and no rules are available).</param>
/// <param name="StatusCode">Final HTTP status code, when a response was received.</param>
/// <param name="Error">Network/error detail when no status code applies.</param>
/// <param name="ObservedAt">Timestamp of the resolution attempt.</param>
/// <param name="FirstUnreachableAt">First time this host was observed unreachable (kept until it recovers).</param>
/// <param name="LastGoodDocument">Last successfully fetched document from an earlier audit of the same project, when fresh.</param>
/// <param name="LastGoodFetchedAt">Date of the last-good copy used (recorded on the finding).</param>
/// <param name="Attempts">Number of fetch attempts performed (1 + bounded retries).</param>
/// <param name="RetryAfter">Retry-After hint observed on a 429 response, when present.</param>
public sealed record RobotsFetchOutcome(
    string Host,
    RobotsFetchStatus Status,
    RobotsDocument Document,
    DateTimeOffset ObservedAt,
    int? StatusCode = null,
    string? Error = null,
    DateTimeOffset? FirstUnreachableAt = null,
    RobotsDocument? LastGoodDocument = null,
    DateTimeOffset? LastGoodFetchedAt = null,
    int Attempts = 1,
    TimeSpan? RetryAfter = null)
{
    /// <summary>True when the robots document could not be fetched.</summary>
    public bool IsUnreachable => Status == RobotsFetchStatus.Unreachable;

    /// <summary>True when rules come from the last-good copy of an earlier audit.</summary>
    public bool UsedLastGood => LastGoodDocument is not null;
}

/// <summary>
/// Policy decision for an unreachable robots document (§4.4.1): crawl-and-flag
/// (default) crawls with the last-good rules when available, otherwise with no
/// robots rules and the audit marked as run without robots rules; skip-host
/// does not crawl the host while it is unreachable.
/// </summary>
/// <param name="MayCrawl">Whether the host may be crawled.</param>
/// <param name="Rules">Robots rules to apply while crawling.</param>
/// <param name="UsedLastGood">Rules come from the last-good copy.</param>
/// <param name="RunWithoutRobotsRules">The audit crawls this host with no robots rules.</param>
/// <param name="Reason">Stable decision reason for evidence.</param>
/// <param name="Policy">Policy the decision was made under.</param>
public sealed record RobotsCrawlDecision(
    bool MayCrawl,
    RobotsDocument Rules,
    bool UsedLastGood,
    bool RunWithoutRobotsRules,
    string Reason,
    RobotsUnreachablePolicy Policy = RobotsUnreachablePolicy.CrawlAndFlag);

/// <summary>
/// Evaluates the configured unreachable-robots policy (§4.4.1, CR-032/D-041).
/// </summary>
public static class RobotsUnreachableDecision
{
    /// <summary>Stable reason: robots.txt was available.</summary>
    public const string ReasonAvailable = "robots-available";

    /// <summary>Stable reason: skip-host policy, host not crawled while unreachable.</summary>
    public const string ReasonSkipHost = "skip-host";

    /// <summary>Stable reason: last-good rules from an earlier audit applied.</summary>
    public const string ReasonLastGood = "last-good";

    /// <summary>Stable reason: no rules available, crawl without robots rules.</summary>
    public const string ReasonNoRobotsRules = "no-robots-rules";

    /// <summary>
    /// Decides whether and how to crawl a host given its robots outcome and the
    /// configured policy. The default policy is crawl-and-flag.
    /// </summary>
    /// <param name="outcome">Resolved robots outcome.</param>
    /// <param name="policy">Configured unreachable policy.</param>
    /// <returns>The crawl decision.</returns>
    public static RobotsCrawlDecision Decide(RobotsFetchOutcome outcome, RobotsUnreachablePolicy policy = RobotsUnreachablePolicy.CrawlAndFlag)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        if (!outcome.IsUnreachable)
        {
            return new RobotsCrawlDecision(true, outcome.Document, false, false, ReasonAvailable, policy);
        }

        if (policy == RobotsUnreachablePolicy.SkipHost)
        {
            return new RobotsCrawlDecision(false, new RobotsDocument([], []), false, false, ReasonSkipHost, policy);
        }

        return outcome.LastGoodDocument is { } lastGood
            ? new RobotsCrawlDecision(true, lastGood, true, false, ReasonLastGood, policy)
            : new RobotsCrawlDecision(true, new RobotsDocument([], []), false, true, ReasonNoRobotsRules, policy);
    }
}

/// <summary>
/// Last-good robots.txt freshness window (§4.4.1 condition 2): a copy is used
/// only when fetched within the previous 30 days; the finding records the date
/// of the copy used.
/// </summary>
public static class RobotsLastGoodPolicy
{
    /// <summary>Maximum age of a last-good robots.txt copy.</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(30);

    /// <summary>True when a copy fetched at <paramref name="fetchedAt"/> is still usable at <paramref name="now"/>.</summary>
    /// <param name="fetchedAt">Fetch timestamp of the copy.</param>
    /// <param name="now">Current timestamp.</param>
    /// <returns>True when the copy is within the freshness window.</returns>
    public static bool IsFresh(DateTimeOffset fetchedAt, DateTimeOffset now) => now - fetchedAt <= MaxAge;
}
