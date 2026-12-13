using System.Text.Json;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Crawler.Politeness;

/// <summary>
/// Emits the Critical robots-unreachable finding (FS-CRAWL-001 §4.4.1 item 2,
/// CR-032/D-041; fixture trap <c>robots-503-control</c>). The finding records
/// the status code or error, the unreachable window, the policy applied, and
/// the date of the last-good copy when one was used. Critical maps to
/// <see cref="FindingSeverity.Error"/> in the shared severity vocabulary.
/// </summary>
public static class RobotsUnreachableFindingFactory
{
    private static readonly JsonSerializerOptions EvidenceOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Creates the robots-unreachable finding for one host.
    /// </summary>
    /// <param name="outcome">The unreachable outcome (status/error, window, last-good copy).</param>
    /// <param name="decision">Policy decision applied to the host.</param>
    /// <param name="robotsUrl">Robots.txt URL of the host.</param>
    /// <param name="urlId">The <c>/robots.txt</c> url_record identifier, when materialized.</param>
    /// <returns>A Critical (Error severity) finding in the Indexability category.</returns>
    /// <exception cref="ArgumentException">The outcome is not unreachable.</exception>
    public static FindingDraft Create(
        RobotsFetchOutcome outcome,
        RobotsCrawlDecision decision,
        string robotsUrl,
        long? urlId = null)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        ArgumentNullException.ThrowIfNull(decision);
        ArgumentException.ThrowIfNullOrWhiteSpace(robotsUrl);
        if (!outcome.IsUnreachable)
        {
            throw new ArgumentException("Only unreachable outcomes produce robots-unreachable findings.", nameof(outcome));
        }

        var evidence = JsonSerializer.Serialize(new
        {
            host = outcome.Host,
            robotsUrl,
            statusCode = outcome.StatusCode,
            error = outcome.Error,
            policy = EnumWireNames.ToWireValue(decision.Policy),
            mayCrawl = decision.MayCrawl,
            usedLastGood = decision.UsedLastGood,
            lastGoodFetchedAt = outcome.LastGoodFetchedAt,
            runWithoutRobotsRules = decision.RunWithoutRobotsRules,
            firstUnreachableAt = outcome.FirstUnreachableAt,
            observedAt = outcome.ObservedAt,
            attempts = outcome.Attempts,
            retryAfterSeconds = outcome.RetryAfter?.TotalSeconds,
        }, EvidenceOptions);

        return new FindingDraft(
            FindingRuleKeys.IndexabilityRobotsUnreachable,
            AuditCategory.Indexability,
            FindingSeverity.Error,
            urlId,
            evidence,
            RecommendationKey: null);
    }
}
