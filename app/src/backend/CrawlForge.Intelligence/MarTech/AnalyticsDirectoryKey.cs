using System.Diagnostics.CodeAnalysis;

namespace CrawlForge.Intelligence.MarTech;

/// <summary>
/// Directory-coverage grouping key for one audited URL (CR-035 §2): the
/// normalized origin and the URL's direct parent directory. The derivation is
/// pure and consumes only the already-normalized audited URL record
/// (<c>url_records.canonical_url</c>, produced by
/// <see cref="Contracts.Crawl.IUrlCanonicalizer.Canonicalize"/>); it never reads
/// a declared <c>rel=canonical</c> target. Query and fragment are ignored for
/// grouping only, path case is preserved, and escaped separators are never
/// decoded into path separators.
/// </summary>
/// <param name="Origin">Normalized scheme, host and effective port (default port omitted).</param>
/// <param name="Directory">Direct directory, always starting with '/' ('/' is the root bucket).</param>
public sealed record AnalyticsDirectoryKey(string Origin, string Directory)
{
    /// <summary>The root directory bucket ('/').</summary>
    public const string RootDirectory = "/";

    /// <summary>
    /// Derives the grouping key from a normalized audited http(s) URL.
    /// </summary>
    /// <param name="canonicalUrl">Normalized absolute http(s) URL.</param>
    /// <returns>The normalized origin and direct directory.</returns>
    /// <exception cref="ArgumentException">The input is not an absolute http(s) URL.</exception>
    public static AnalyticsDirectoryKey Derive(string canonicalUrl)
    {
        ArgumentNullException.ThrowIfNull(canonicalUrl);
        if (!TryDerive(canonicalUrl, out var key))
        {
            throw new ArgumentException(
                "The normalized audited URL must be an absolute http(s) URL.",
                nameof(canonicalUrl));
        }

        return key;
    }

    /// <summary>
    /// Attempts the derivation. Returns <see langword="false"/> for input that is
    /// not an absolute http(s) URL; no other input is rejected.
    /// </summary>
    /// <param name="canonicalUrl">Normalized absolute http(s) URL.</param>
    /// <param name="key">The derived key when the input is valid.</param>
    /// <returns>Whether the input was an absolute http(s) URL.</returns>
    public static bool TryDerive(string canonicalUrl, [NotNullWhen(true)] out AnalyticsDirectoryKey? key)
    {
        if (string.IsNullOrWhiteSpace(canonicalUrl)
            || !Uri.TryCreate(canonicalUrl, UriKind.Absolute, out var uri)
            || (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
        {
            key = null;
            return false;
        }

        // SchemeAndServer is already the normalized origin: lowercase scheme and
        // host, default port omitted, IPv6 literals bracketed. AbsolutePath keeps
        // reserved octets escaped, so an escaped slash (%2F) is never a separator.
        var origin = uri.GetComponents(UriComponents.SchemeAndServer, UriFormat.UriEscaped);
        key = new AnalyticsDirectoryKey(origin, DirectDirectoryOf(uri.AbsolutePath));
        return true;
    }

    /// <summary>
    /// Returns the direct directory of a normalized path: the path itself when it
    /// ends in '/', otherwise the path up to and including its last '/'. Thus
    /// '/', '/offer' and '/blog' belong to root; '/blog/' and '/blog/post' belong
    /// to '/blog/'; '/blogger/' belongs to '/blogger/'.
    /// </summary>
    /// <param name="path">Normalized absolute path.</param>
    /// <returns>The direct directory, always starting with '/'.</returns>
    public static string DirectDirectoryOf(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return RootDirectory;
        }

        if (path.EndsWith("/", StringComparison.Ordinal))
        {
            return path;
        }

        var lastSeparator = path.LastIndexOf('/');
        return lastSeparator >= 0 ? path[..(lastSeparator + 1)] : RootDirectory;
    }
}
