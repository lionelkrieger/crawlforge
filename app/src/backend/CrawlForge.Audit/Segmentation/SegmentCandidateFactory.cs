using CrawlForge.Audit.Templates;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.Segmentation;

/// <summary>
/// Builds <see cref="SegmentCandidate"/> rows from stored URL facts so segment
/// evaluation reads the same URL records the report surfaces do (§8.7). Pure
/// and offline: no network, no page bodies.
/// </summary>
public static class SegmentCandidateFactory
{
    /// <summary>
    /// Projects one stored URL record into a segment candidate.
    /// </summary>
    /// <param name="record">Stored URL record.</param>
    /// <param name="templateKey">Optional template key assigned to the URL.</param>
    /// <returns>The candidate.</returns>
    public static SegmentCandidate FromUrlRecord(UrlRecordDto record, string? templateKey = null)
    {
        ArgumentNullException.ThrowIfNull(record);

        var path = UrlPathPattern.Extract(record.CanonicalUrl);
        var query = ParseQuery(record.CanonicalUrl);
        return new SegmentCandidate(
            record.Id,
            record.CanonicalUrl,
            record.Host,
            path.Pattern,
            path.Depth,
            path.QueryParameterNames,
            query,
            record.StatusClass.ToString(),
            record.IsIndexable);
    }

    /// <summary>
    /// Parses the query string of a URL into an ordinal dictionary.
    /// </summary>
    /// <param name="url">Absolute URL.</param>
    /// <returns>Query parameters keyed ordinal by name.</returns>
    public static IReadOnlyDictionary<string, string> ParseQuery(string url)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Query))
        {
            return result;
        }

        foreach (var part in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = part.IndexOf('=');
            var rawName = separator < 0 ? part : part[..separator];
            var rawValue = separator < 0 ? string.Empty : part[(separator + 1)..];
            if (rawName.Length == 0)
            {
                continue;
            }

            result[Uri.UnescapeDataString(rawName.Replace('+', ' '))] =
                Uri.UnescapeDataString(rawValue.Replace('+', ' '));
        }

        return result;
    }
}
