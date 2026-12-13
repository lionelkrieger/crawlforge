using System.Globalization;
using System.Text.Json;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Enums;

namespace CrawlForge.Audit.Security;

/// <summary>
/// Security &amp; protocol rule family (FS-CRAWL-001 §7.4 Security &amp; protocol
/// row as amended by CR-017/D-017; CAP-D2-111…CAP-D2-118). One per-URL
/// <see cref="IAuditRuleAnalyzer"/> over the generic rule-host surface, plus the
/// two fact-driven entry points the wiring calls for data the page context does
/// not carry (cookie-security observations from the flow-1 jar; TLS/certificate
/// observations from the fetch layer).
/// </summary>
/// <remarks>
/// <para>
/// Pure and offline: every check is a function of the stored page context
/// (URL record, fetch result, parsed/rendered document) and the injected facts —
/// no network, no database reads — so re-audits recompute identically (§9.6).
/// Thread-safe: no mutable instance state.
/// </para>
/// <para>
/// Single-producer boundaries: HTTPS→HTTP redirect downgrades stay with the
/// CR-029 redirect family; WAF challenge detections stay with the WAF family;
/// this family never emits those keys.
/// </para>
/// <para>
/// Registration (DI + <c>AuditRuleHost</c> adapter list + <c>AuditRuleCatalog</c>
/// seeding) is the WP-12-17 wiring seam. The cookie and transport entry points
/// are invoked by the engine's analyze phase with the per-audit jar
/// observations and the fetch-layer TLS facts respectively.
/// </para>
/// </remarks>
public sealed class SecurityRuleAnalyzer : IAuditRuleAnalyzer
{
    private static readonly IReadOnlyList<string> RuleKeys =
    [
        SecurityRuleKeys.HttpsUsage,
        SecurityRuleKeys.CertificateValidity,
        SecurityRuleKeys.SecurityHeaders,
        SecurityRuleKeys.MixedContent,
        SecurityRuleKeys.CookieAttributes,
        SecurityRuleKeys.InsecureResource,
        SecurityRuleKeys.InformationDisclosure,
        SecurityRuleKeys.TlsConfiguration,
    ];

    private static readonly string[] VerboseErrorMarkers =
    [
        "Server Error in",
        "Exception Details:",
        "StackTrace",
        "Fatal error:",
        "Parse error:",
        "SQL syntax;",
    ];

    private readonly SecurityRuleOptions _options;

    /// <summary>Creates the family with local configuration.</summary>
    /// <param name="options">Security options; null uses the bundled defaults.</param>
    public SecurityRuleAnalyzer(SecurityRuleOptions? options = null)
    {
        _options = options ?? SecurityRuleOptions.Default;
        _options.Validate();
    }

    /// <inheritdoc />
    public IReadOnlyList<string> SupportedRuleKeys => RuleKeys;

    /// <inheritdoc />
    public Task<IReadOnlyList<FindingDraft>> AnalyzeAsync(
        PageAuditContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_options.Enabled)
        {
            return Task.FromResult<IReadOnlyList<FindingDraft>>([]);
        }

        var pageUrl = ResolvePageUrl(context);
        var scheme = SchemeOf(pageUrl);
        var findings = new List<FindingDraft>();

        if (_options.HttpsUsage && scheme is not null && !string.Equals(scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            findings.Add(Finding(
                SecurityRuleKeys.HttpsUsage,
                FindingSeverity.Warning,
                context.Url.Id,
                new
                {
                    check = "https-usage",
                    url = pageUrl,
                    scheme,
                    recommendation = "Serve the page over HTTPS and redirect HTTP to HTTPS.",
                }));
        }

        if (context.Fetch is { } fetch)
        {
            if (_options.SecurityHeaders)
            {
                findings.AddRange(EvaluateHeaders(context.Url.Id, pageUrl, fetch.Headers));
            }

            if (_options.InformationDisclosure)
            {
                findings.AddRange(EvaluateHeaderDisclosure(context.Url.Id, fetch.Headers));
            }
        }

        var document = context.RenderedDocument ?? context.Document;
        if (document is not null)
        {
            var references = SecurityResourceScanner.Scan(document);
            var resolved = ResolveReferences(pageUrl, references);

            if (_options.MixedContent && string.Equals(scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                findings.AddRange(EvaluateMixedContent(context.Url.Id, pageUrl, resolved));
            }

            if (_options.InsecureResources && !string.Equals(scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                findings.AddRange(EvaluateInsecureExternalResources(context.Url.Id, pageUrl, resolved));
            }

            if (_options.InformationDisclosure)
            {
                findings.AddRange(EvaluateDocumentDisclosure(context.Url.Id, document, context.Url.FinalStatusCode));
            }
        }

        if (_options.CertificateValidity
            && string.Equals(scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            && context.Url.StatusClass == CrawlStatusClass.FetchError)
        {
            findings.Add(Finding(
                SecurityRuleKeys.CertificateValidity,
                FindingSeverity.Notice,
                context.Url.Id,
                new
                {
                    check = "certificate-validity",
                    measurement = "not-recorded",
                    url = pageUrl,
                    statusClass = context.Url.StatusClass.ToString(),
                    reason = "The HTTPS fetch failed and no TLS outcome was recorded with the URL record (FS-CRAWL-001 §5.4); the certificate status is not measurable from the captured surface.",
                }));
        }

        return Task.FromResult<IReadOnlyList<FindingDraft>>(findings);
    }

    /// <summary>
    /// Evaluates cookie security attributes (CAP-D2-115) from the flow-1 jar's
    /// observations, adapted to <see cref="CookieSecurityFact"/>. One finding
    /// per cookie (deduplicated by name/domain/path, latest observation wins).
    /// </summary>
    /// <param name="urlId">URL record that received the cookies.</param>
    /// <param name="facts">Cookie-security observations from the per-audit jar.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Findings for cookies with a Secure/HttpOnly/SameSite gap.</returns>
    public IReadOnlyList<FindingDraft> AnalyzeCookies(
        long urlId,
        IReadOnlyList<CookieSecurityFact> facts,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(facts);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_options.Enabled || !_options.CookieAttributes)
        {
            return [];
        }

        var latest = new Dictionary<string, CookieSecurityFact>(StringComparer.Ordinal);
        foreach (var fact in facts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(fact.Name))
            {
                continue;
            }

            var key = $"{fact.Name}|{fact.Domain}|{fact.Path}";
            if (!latest.TryGetValue(key, out var existing) || fact.ObservedAt >= existing.ObservedAt)
            {
                latest[key] = fact;
            }
        }

        var findings = new List<FindingDraft>(latest.Count);
        foreach (var fact in latest.Values.OrderBy(f => f.Name, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var issues = new List<string>();

            if (!fact.Secure)
            {
                issues.Add("secure");
            }

            if (!fact.HttpOnly)
            {
                issues.Add("http-only");
            }

            if (string.IsNullOrWhiteSpace(fact.SameSite))
            {
                issues.Add("samesite-missing");
            }
            else if (string.Equals(fact.SameSite, "none", StringComparison.OrdinalIgnoreCase) && !fact.Secure)
            {
                issues.Add("samesite-none-without-secure");
            }

            if (issues.Count == 0)
            {
                continue;
            }

            findings.Add(Finding(
                SecurityRuleKeys.CookieAttributes,
                FindingSeverity.Warning,
                urlId,
                new
                {
                    check = "cookie-attributes",
                    name = fact.Name,
                    domain = fact.Domain,
                    path = fact.Path,
                    secure = fact.Secure,
                    httpOnly = fact.HttpOnly,
                    sameSite = fact.SameSite,
                    isSession = fact.IsSession,
                    sourceUrl = fact.SourceUrl,
                    issues,
                    recommendation = "Set Secure and HttpOnly on session cookies and an explicit SameSite (Strict or Lax).",
                }));
        }

        return findings;
    }

    /// <summary>
    /// Task-relative convenience wrapper for the engine's async analyze phase.
    /// </summary>
    /// <param name="urlId">URL record that received the cookies.</param>
    /// <param name="facts">Cookie-security observations.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The finding task.</returns>
    public Task<IReadOnlyList<FindingDraft>> AnalyzeCookiesAsync(
        long urlId,
        IReadOnlyList<CookieSecurityFact> facts,
        CancellationToken cancellationToken = default) => Task.FromResult(AnalyzeCookies(urlId, facts, cancellationToken));

    /// <summary>
    /// Evaluates certificate validity (CAP-D2-112) and basic TLS configuration
    /// (CAP-D2-118) from transport observations. When no observation exists for
    /// the page the checks are silent — they never invent a verdict.
    /// </summary>
    /// <param name="urlId">URL record the observations belong to.</param>
    /// <param name="facts">Transport/TLS observations from the fetch layer.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Certificate and TLS findings.</returns>
    public IReadOnlyList<FindingDraft> AnalyzeTransport(
        long urlId,
        IReadOnlyList<SecurityTransportFact> facts,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(facts);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_options.Enabled || (!_options.CertificateValidity && !_options.TlsConfiguration))
        {
            return [];
        }

        var findings = new List<FindingDraft>();
        var now = DateTimeOffset.UtcNow;

        foreach (var fact in facts)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_options.CertificateValidity)
            {
                var certificateFinding = EvaluateCertificate(fact, now);
                if (certificateFinding is not null)
                {
                    findings.Add(Finding(SecurityRuleKeys.CertificateValidity, certificateFinding.Value.Severity, urlId, certificateFinding.Value.Evidence));
                }
            }

            if (_options.TlsConfiguration)
            {
                findings.AddRange(EvaluateTls(fact, urlId));
            }
        }

        return findings;
    }

    /// <summary>
    /// Task-relative convenience wrapper for the engine's async analyze phase.
    /// </summary>
    /// <param name="urlId">URL record the observations belong to.</param>
    /// <param name="facts">Transport/TLS observations.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The finding task.</returns>
    public Task<IReadOnlyList<FindingDraft>> AnalyzeTransportAsync(
        long urlId,
        IReadOnlyList<SecurityTransportFact> facts,
        CancellationToken cancellationToken = default) => Task.FromResult(AnalyzeTransport(urlId, facts, cancellationToken));

    private (FindingSeverity Severity, object Evidence)? EvaluateCertificate(SecurityTransportFact fact, DateTimeOffset now)
    {
        if (fact.CertificateStatus is CertificateStatus.Invalid or CertificateStatus.SelfSigned)
        {
            return (FindingSeverity.Error, new
            {
                check = "certificate-validity",
                measurement = "observed",
                url = fact.Url,
                certificateStatus = fact.CertificateStatus.ToString(),
                subject = fact.CertificateSubject,
                issuer = fact.CertificateIssuer,
                recommendation = "Serve a certificate from a trusted authority that matches the host name.",
            });
        }

        if (fact.CertificateStatus is CertificateStatus.Expired)
        {
            return (FindingSeverity.Error, new
            {
                check = "certificate-validity",
                measurement = "observed",
                url = fact.Url,
                certificateStatus = fact.CertificateStatus.ToString(),
                notAfter = fact.CertificateNotAfter,
                recommendation = "Renew the expired certificate.",
            });
        }

        if (fact.CertificateStatus == CertificateStatus.Unknown)
        {
            return (FindingSeverity.Notice, new
            {
                check = "certificate-validity",
                measurement = "unknown",
                url = fact.Url,
                handshakeSucceeded = fact.HandshakeSucceeded,
                failure = fact.Failure,
                reason = "A TLS observation was recorded but the certificate status could not be classified.",
            });
        }

        if (fact.CertificateNotAfter is { } notAfter)
        {
            if (notAfter <= now)
            {
                return (FindingSeverity.Error, new
                {
                    check = "certificate-validity",
                    measurement = "observed",
                    url = fact.Url,
                    certificateStatus = "Expired",
                    notAfter,
                    recommendation = "Renew the expired certificate.",
                });
            }

            if (notAfter <= now.AddDays(_options.CertificateExpiryWarningDays))
            {
                return (FindingSeverity.Warning, new
                {
                    check = "certificate-validity",
                    measurement = "observed",
                    url = fact.Url,
                    certificateStatus = fact.CertificateStatus.ToString(),
                    notAfter,
                    daysRemaining = Math.Max(0, (notAfter - now).TotalDays),
                    recommendation = "Plan certificate renewal before it expires.",
                });
            }
        }

        return null;
    }

    private IEnumerable<FindingDraft> EvaluateTls(SecurityTransportFact fact, long urlId)
    {
        if (string.IsNullOrWhiteSpace(fact.TlsVersion))
        {
            yield break;
        }

        if (!Version.TryParse(fact.TlsVersion, out var version))
        {
            yield break;
        }

        if (!Version.TryParse(_options.MinimumTlsVersion, out var minimum))
        {
            yield break;
        }

        if (version < minimum)
        {
            yield return Finding(
                SecurityRuleKeys.TlsConfiguration,
                FindingSeverity.Warning,
                urlId,
                new
                {
                    check = "tls-configuration",
                    measurement = "observed",
                    url = fact.Url,
                    tlsVersion = fact.TlsVersion,
                    minimumTlsVersion = _options.MinimumTlsVersion,
                    recommendation = "Disable legacy TLS versions and require TLS 1.2 or newer.",
                });
        }
    }

    private IEnumerable<FindingDraft> EvaluateHeaders(long urlId, string pageUrl, IReadOnlyDictionary<string, string> headers)
    {
        var missing = new List<string>();
        var weak = new List<object>();

        foreach (var requirement in _options.RequiredHeaders)
        {
            if (!TryGetHeader(headers, requirement.Name, out var value))
            {
                if (string.Equals(requirement.Name, "strict-transport-security", StringComparison.OrdinalIgnoreCase))
                {
                    // HSTS is only meaningful on HTTPS; on a plain-HTTP page the
                    // HTTPS-usage finding already covers transport security.
                    if (string.Equals(SchemeOf(pageUrl), Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                    {
                        missing.Add(requirement.Name);
                    }
                }
                else
                {
                    missing.Add(requirement.Name);
                }

                continue;
            }

            if (string.Equals(requirement.Name, "strict-transport-security", StringComparison.OrdinalIgnoreCase))
            {
                var maxAge = ParseHstsMaxAge(value);
                if (maxAge is null || maxAge < _options.HstsMinimumMaxAge)
                {
                    weak.Add(new { name = requirement.Name, value, reason = "HSTS max-age is below the configured minimum.", maxAge });
                }
            }
            else if (string.Equals(requirement.Name, "x-content-type-options", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.Equals(value.Trim(), "nosniff", StringComparison.OrdinalIgnoreCase))
                {
                    weak.Add(new { name = requirement.Name, value, reason = "X-Content-Type-Options is not 'nosniff'." });
                }
            }
            else if (string.Equals(requirement.Name, "x-frame-options", StringComparison.OrdinalIgnoreCase))
            {
                var csp = TryGetHeader(headers, "content-security-policy", out var policy) ? policy : null;
                var protectedAgainstClickjacking = value.Trim().Length > 0
                    || (csp is not null && csp.Contains("frame-ancestors", StringComparison.OrdinalIgnoreCase));
                if (!protectedAgainstClickjacking)
                {
                    weak.Add(new { name = requirement.Name, value, reason = "No X-Frame-Options or CSP frame-ancestors directive." });
                }
            }
        }

        if (missing.Count == 0 && weak.Count == 0)
        {
            return [];
        }

        return
        [
            Finding(
                SecurityRuleKeys.SecurityHeaders,
                FindingSeverity.Warning,
                urlId,
                new
                {
                    check = "security-headers",
                    url = pageUrl,
                    missing,
                    weak,
                    recommendation = "Deploy the missing security headers with secure baseline values.",
                })
        ];
    }

    private IEnumerable<FindingDraft> EvaluateMixedContent(
        long urlId,
        string pageUrl,
        IReadOnlyList<ResolvedResource> resources)
    {
        var reported = new HashSet<string>(StringComparer.Ordinal);

        foreach (var resource in resources)
        {
            if (!string.Equals(resource.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var key = $"{resource.ResolvedUrl}|{resource.Reference.Tag}|{resource.Reference.Attribute}";
            if (!reported.Add(key))
            {
                continue;
            }

            yield return Finding(
                SecurityRuleKeys.MixedContent,
                resource.Reference.Context == SecurityResourceContext.Active ? FindingSeverity.Error : FindingSeverity.Warning,
                urlId,
                new
                {
                    check = "mixed-content",
                    tag = resource.Reference.Tag,
                    attribute = resource.Reference.Attribute,
                    rawValue = resource.Reference.RawValue,
                    resolvedUrl = resource.ResolvedUrl,
                    scheme = resource.Scheme,
                    pageScheme = SchemeOf(pageUrl),
                    context = resource.Reference.Context.ToString().ToLowerInvariant(),
                    kind = resource.Reference.Kind.ToString().ToLowerInvariant(),
                    recommendation = "Reference the resource over HTTPS (or a protocol-relative/relative URL).",
                });
        }
    }

    private IEnumerable<FindingDraft> EvaluateInsecureExternalResources(
        long urlId,
        string pageUrl,
        IReadOnlyList<ResolvedResource> resources)
    {
        var reported = new HashSet<string>(StringComparer.Ordinal);
        var pageHost = HostOf(pageUrl);

        foreach (var resource in resources)
        {
            if (!string.Equals(resource.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!IsExternal(resource.Host, pageHost))
            {
                continue;
            }

            var key = $"{resource.ResolvedUrl}|{resource.Reference.Tag}|{resource.Reference.Attribute}";
            if (!reported.Add(key))
            {
                continue;
            }

            yield return Finding(
                SecurityRuleKeys.InsecureResource,
                FindingSeverity.Warning,
                urlId,
                new
                {
                    check = "insecure-external-resource",
                    tag = resource.Reference.Tag,
                    attribute = resource.Reference.Attribute,
                    resolvedUrl = resource.ResolvedUrl,
                    host = resource.Host,
                    pageHost,
                    scheme = resource.Scheme,
                    kind = resource.Reference.Kind.ToString().ToLowerInvariant(),
                    recommendation = "Upgrade the external reference to HTTPS.",
                });
        }
    }

    private IEnumerable<FindingDraft> EvaluateHeaderDisclosure(long urlId, IReadOnlyDictionary<string, string> headers)
    {
        foreach (var name in _options.DisclosureHeaders)
        {
            if (!TryGetHeader(headers, name, out var value))
            {
                continue;
            }

            yield return Finding(
                SecurityRuleKeys.InformationDisclosure,
                FindingSeverity.Warning,
                urlId,
                new
                {
                    check = "information-disclosure",
                    kind = "header",
                    name,
                    value,
                    recommendation = "Suppress the version-disclosing response header.",
                });
        }
    }

    private IEnumerable<FindingDraft> EvaluateDocumentDisclosure(long urlId, DomDocument document, int? statusCode)
    {
        var title = TextOfTag(document.Root, "title");
        var bodyText = TextContent(document.Root);

        if (!string.IsNullOrWhiteSpace(title) && title.Contains("Index of /", StringComparison.OrdinalIgnoreCase))
        {
            yield return Finding(
                SecurityRuleKeys.InformationDisclosure,
                FindingSeverity.Warning,
                urlId,
                new
                {
                    check = "information-disclosure",
                    kind = "directory-listing",
                    snippet = title.Length > 200 ? title[..200] : title,
                    recommendation = "Disable directory listing on the web server.",
                });
        }

        if (statusCode is >= 500 && !string.IsNullOrWhiteSpace(bodyText))
        {
            foreach (var marker in VerboseErrorMarkers)
            {
                var index = bodyText.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (index < 0)
                {
                    continue;
                }

                var start = Math.Max(0, index - 40);
                var length = Math.Min(bodyText.Length - start, marker.Length + 80);
                yield return Finding(
                    SecurityRuleKeys.InformationDisclosure,
                    FindingSeverity.Warning,
                    urlId,
                    new
                    {
                        check = "information-disclosure",
                        kind = "verbose-error",
                        statusCode,
                        marker,
                        snippet = bodyText.Substring(start, length),
                        recommendation = "Serve a generic error page without stack traces or server banners.",
                    });
            }
        }
    }

    private static IReadOnlyList<ResolvedResource> ResolveReferences(
        string pageUrl,
        IReadOnlyList<SecurityResourceReference> references)
    {
        var results = new List<ResolvedResource>(references.Count);
        if (!Uri.TryCreate(pageUrl, UriKind.Absolute, out var baseUri))
        {
            return results;
        }

        foreach (var reference in references)
        {
            if (string.IsNullOrWhiteSpace(reference.RawValue))
            {
                continue;
            }

            if (!Uri.TryCreate(baseUri, reference.RawValue.Trim(), out var resolved))
            {
                continue;
            }

            if (!resolved.IsAbsoluteUri || string.IsNullOrEmpty(resolved.Host))
            {
                continue;
            }

            results.Add(new ResolvedResource(
                reference,
                resolved.AbsoluteUri,
                resolved.Scheme,
                resolved.Host));
        }

        return results;
    }

    private static string ResolvePageUrl(PageAuditContext context)
    {
        if (context.Fetch is { } fetch && Uri.TryCreate(fetch.FinalUrl, UriKind.Absolute, out _))
        {
            return fetch.FinalUrl;
        }

        if (Uri.TryCreate(context.Url.CanonicalUrl, UriKind.Absolute, out _))
        {
            return context.Url.CanonicalUrl;
        }

        return context.Document?.Url ?? context.Url.CanonicalUrl;
    }

    private static string? SchemeOf(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Scheme : null;

    private static string? HostOf(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host : null;

    private static bool IsExternal(string? host, string? pageHost) =>
        !string.IsNullOrWhiteSpace(host)
        && !string.IsNullOrWhiteSpace(pageHost)
        && !string.Equals(host, pageHost, StringComparison.OrdinalIgnoreCase);

    private static bool TryGetHeader(IReadOnlyDictionary<string, string> headers, string name, out string value)
    {
        foreach (var (key, headerValue) in headers)
        {
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
            {
                value = headerValue;
                return true;
            }
        }

        value = string.Empty;
        return false;
    }

    private static long? ParseHstsMaxAge(string value)
    {
        foreach (var part in value.Split(';'))
        {
            var trimmed = part.Trim();
            if (!trimmed.StartsWith("max-age=", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var digits = trimmed["max-age=".Length..].Trim();
            if (long.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out var maxAge))
            {
                return maxAge;
            }
        }

        return null;
    }

    private static string TextOfTag(DomNode node, string tagName)
    {
        if (string.Equals(node.TagName, tagName, StringComparison.OrdinalIgnoreCase))
        {
            return node.TextContent;
        }

        foreach (var child in node.Children)
        {
            var text = TextOfTag(child, tagName);
            if (!string.IsNullOrWhiteSpace(text))
            {
                return text;
            }
        }

        return string.Empty;
    }

    private static string TextContent(DomNode node)
    {
        var builder = new System.Text.StringBuilder();
        AppendText(node, builder);
        return builder.ToString();
    }

    private static void AppendText(DomNode node, System.Text.StringBuilder builder)
    {
        if (!string.IsNullOrEmpty(node.TextContent))
        {
            builder.Append(node.TextContent).Append(' ');
        }

        foreach (var child in node.Children)
        {
            AppendText(child, builder);
        }
    }

    private static FindingDraft Finding(string ruleKey, FindingSeverity severity, long urlId, object evidence) =>
        new(
            ruleKey,
            AuditCategory.SecurityAndProtocol,
            severity,
            urlId,
            JsonSerializer.Serialize(evidence, SecurityJson.Options),
            RecommendationKeys.ForRule(ruleKey));

    private sealed record ResolvedResource(
        SecurityResourceReference Reference,
        string ResolvedUrl,
        string Scheme,
        string? Host);
}
