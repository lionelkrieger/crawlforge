using System.Text;
using System.Text.RegularExpressions;

namespace CrawlForge.Audit.Templates;

/// <summary>
/// URL path-pattern extraction (FS-CRAWL-001 §7.20: templates are "named by
/// their dominant URL pattern"; §7.20 also makes URL path patterns the fallback
/// for adaptive capture and click-discovery deduplication).
/// </summary>
/// <remarks>
/// <para>
/// The pattern is the URL path with literals preserved and variable segments
/// collapsed to <c>*</c>. The first segment (the section, for example
/// <c>pages</c>) is preserved literally whenever it is not itself variable, so a
/// template is named after its dominant URL pattern rather than a bare wildcard.
/// A leading host is not part of the pattern; a trailing slash is normalized away
/// so <c>/pages/a</c> and <c>/pages/b/</c> share a pattern.
/// </para>
/// <para>
/// Parameter usage is reported separately: the query parameter names (ordinal
/// sorted) and whether a query is present, so segment rules and parameter
/// analysis can consume them without re-parsing.
/// </para>
/// <para>Pure and offline; thread-safe.</para>
/// </remarks>
public static partial class UrlPathPattern
{
    private static readonly Regex GuidPattern = new(
        "^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex NumericPattern = new(
        "^-?\\d+(?:[.,]\\d+)?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex DatePattern = new(
        "^\\d{4}(?:[-/]\\d{2}(?:[-/]\\d{2})?)?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex HashPattern = new(
        "^[0-9a-fA-F]{16,}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex IdentifierPattern = new(
        "^[0-9A-Za-z]{20,}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    /// Extracts the URL path pattern, depth and query-parameter usage.
    /// </summary>
    /// <param name="url">Absolute canonical URL.</param>
    /// <returns>
    /// The pattern, the non-empty segment count, whether a query is present and
    /// the distinct query parameter names (ordinal sorted). All defaults for a
    /// non-http or unparseable URL.
    /// </returns>
    public static UrlPathFacts Extract(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return new UrlPathFacts("/", 0, false, []);
        }

        var segments = SplitSegments(uri.AbsolutePath);
        var patternSegments = new string[segments.Count];
        for (var i = 0; i < segments.Count; i++)
        {
            // The first segment names the section (§7.20 "named by their
            // dominant URL pattern") and stays literal; every later segment is
            // the page's own identity (slug, id, date, title) and collapses to a
            // wildcard. This keeps the section in the name while still grouping
            // every page of that section.
            patternSegments[i] = i == 0 ? segments[i] : "*";
        }

        var builder = new StringBuilder("/");
        builder.Append(string.Join('/', patternSegments));

        var query = ParseQueryParameterNames(uri.Query);
        return new UrlPathFacts(
            builder.ToString(),
            segments.Count,
            query.Count > 0,
            query);
    }

    /// <summary>
    /// True when a segment is variable (an identifier, a number, a date or a
    /// content hash) rather than a literal path word.
    /// </summary>
    /// <param name="segment">Path segment.</param>
    /// <returns>True when the segment is variable.</returns>
    public static bool IsVariable(string segment)
    {
        if (string.IsNullOrEmpty(segment))
        {
            return false;
        }

        var decoded = Uri.UnescapeDataString(segment);
        return GuidPattern.IsMatch(decoded)
            || NumericPattern.IsMatch(decoded)
            || DatePattern.IsMatch(decoded)
            || HashPattern.IsMatch(decoded)
            || IdentifierPattern.IsMatch(decoded)
            || decoded.Contains('(', StringComparison.Ordinal);
    }

    private static List<string> SplitSegments(string path)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var result = new List<string>(segments.Length);
        foreach (var segment in segments)
        {
            if (string.Equals(segment, ".", StringComparison.Ordinal)
                || string.Equals(segment, "..", StringComparison.Ordinal))
            {
                continue;
            }

            result.Add(segment);
        }

        return result;
    }

    private static List<string> ParseQueryParameterNames(string query)
    {
        var names = new SortedSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(query))
        {
            return [];
        }

        var trimmed = query.TrimStart('?');
        foreach (var part in trimmed.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = part.IndexOf('=');
            var name = separator < 0 ? part : part[..separator];
            if (name.Length == 0)
            {
                continue;
            }

            try
            {
                names.Add(Uri.UnescapeDataString(name.Replace('+', ' ')));
            }
            catch (UriFormatException)
            {
                names.Add(name);
            }
        }

        return names.ToList();
    }
}

/// <summary>
/// URL path facts produced by <see cref="UrlPathPattern.Extract"/>.
/// </summary>
/// <param name="Pattern">Path pattern with variable segments collapsed to <c>*</c>.</param>
/// <param name="Depth">Number of non-empty path segments.</param>
/// <param name="HasQuery">Whether the URL carries a query string.</param>
/// <param name="QueryParameterNames">Distinct query parameter names, ordinal sorted.</param>
public sealed record UrlPathFacts(
    string Pattern,
    int Depth,
    bool HasQuery,
    IReadOnlyList<string> QueryParameterNames);
