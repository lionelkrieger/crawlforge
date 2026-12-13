using System.Text.Json;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Crawler.Politeness;

/// <summary>
/// Reads the unreachable-robots policy from the configuration behaviour
/// document (<c>crawl_configurations.scope_rules_json</c>, §4.4.1; member
/// <see cref="CrawlBehaviourDocument.RobotsPolicy"/>). Absent, null, or an
/// unknown token preserves the documented crawl-and-flag default.
/// </summary>
public static class RobotsPolicyReader
{
    /// <summary>
    /// Reads the policy from a behaviour-document JSON payload.
    /// </summary>
    /// <param name="behaviourJson">Behaviour document JSON, or null when absent.</param>
    /// <returns>The configured policy, defaulting to crawl-and-flag.</returns>
    public static RobotsUnreachablePolicy Read(string? behaviourJson)
    {
        if (string.IsNullOrWhiteSpace(behaviourJson))
        {
            return RobotsUnreachablePolicy.CrawlAndFlag;
        }

        try
        {
            using var document = JsonDocument.Parse(behaviourJson);
            return Read(document.RootElement);
        }
        catch (JsonException)
        {
            return RobotsUnreachablePolicy.CrawlAndFlag;
        }
    }

    /// <summary>
    /// Reads the policy from an already-parsed behaviour document.
    /// </summary>
    /// <param name="behaviourDocument">Behaviour document root element.</param>
    /// <returns>The configured policy, defaulting to crawl-and-flag.</returns>
    public static RobotsUnreachablePolicy Read(JsonElement behaviourDocument)
    {
        if (behaviourDocument.ValueKind != JsonValueKind.Object ||
            !behaviourDocument.TryGetProperty(CrawlBehaviourDocument.RobotsPolicy, out var value))
        {
            return RobotsUnreachablePolicy.CrawlAndFlag;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            return RobotsUnreachablePolicy.CrawlAndFlag;
        }

        return EnumWireNames.TryParse<RobotsUnreachablePolicy>(value.GetString(), out var policy)
            ? policy
            : RobotsUnreachablePolicy.CrawlAndFlag;
    }
}
