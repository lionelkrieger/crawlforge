using System.Text.Json;

namespace CrawlForge.Audit.Security;

/// <summary>
/// One HTTP security header checked by <see cref="SecurityRuleKeys.SecurityHeaders"/>
/// (CAP-D2-113), with the bundled default severity driver.
/// </summary>
/// <param name="Name">Lowercase header name.</param>
/// <param name="Recommendation">Generic remediation guidance for the header.</param>
public sealed record SecurityHeaderRequirement(string Name, string Recommendation);

/// <summary>
/// Security rule configuration (FS-CRAWL-001 §7.1/§7.5: enabled categories and
/// per-rule thresholds stored locally; application defaults come from the rule
/// definitions). All checks are on by default — the family is a read-only,
/// always-on detector set (D-033 precedent), and the host's category filter is
/// the outer toggle.
/// </summary>
public sealed record SecurityRuleOptions
{
    /// <summary>Master switch for the whole family. Default on.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>
    /// CAP-D2-111: report pages served over insecure HTTP, HTTPS-served pages
    /// with an insecure form action, and (through the site pass) a site that
    /// serves HTTP without an HTTP-to-HTTPS redirect.
    /// </summary>
    public bool HttpsUsage { get; init; } = true;

    /// <summary>
    /// CAP-D2-112: report certificate validity problems.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>D-046 (2026-12-13) — BLOCKED-ON-CONTRACT, dormant by default.</b>
    /// FS-CRAWL-001 §5.4 requires the fetch layer to record the TLS outcome, but
    /// no contract member or schema carrier exists yet: the locked
    /// <c>HttpFetchResult</c> and <c>UrlRecordDto</c> carry no TLS member and
    /// <c>url_records</c> has no JSON carrier. The serialized WP-12-A2 amendment
    /// (wave-12-V1A) adds <c>HttpFetchResult.TlsOutcomeJson</c> +
    /// <c>url_records.tls_outcome_json</c> (migration v8); WP-12-03 is then
    /// reopened for the two fact-driven rule checks.
    /// </para>
    /// <para>
    /// Until then this option is <c>false</c> so the check can never fire in a
    /// real audit: <see cref="SecurityRuleAnalyzer"/> has no fact source and a
    /// certificate verdict invented from the page context would violate D-046.
    /// The evaluator itself is retained (armed, not deleted) so the reopen only
    /// has to supply facts and turn the option on.
    /// </para>
    /// </remarks>
    public bool CertificateValidity { get; init; } = false;

    /// <summary>CAP-D2-113: report missing or weak security headers.</summary>
    public bool SecurityHeaders { get; init; } = true;

    /// <summary>CAP-D2-114: report mixed content on HTTPS pages.</summary>
    public bool MixedContent { get; init; } = true;

    /// <summary>CAP-D2-115: report cookie security-attribute gaps.</summary>
    public bool CookieAttributes { get; init; } = true;

    /// <summary>CAP-D2-116: report insecure external resources.</summary>
    public bool InsecureResources { get; init; } = true;

    /// <summary>CAP-D2-117: report information disclosure.</summary>
    public bool InformationDisclosure { get; init; } = true;

    /// <summary>
    /// CAP-D2-118: report weak TLS configuration.
    /// </summary>
    /// <remarks>
    /// <b>D-046 (2026-12-13) — BLOCKED-ON-CONTRACT, dormant by default.</b> Same
    /// blocker and same reopen path as <see cref="CertificateValidity"/>: the
    /// check is a function of the TLS outcome facts WP-12-A2 carries
    /// (<c>SecurityTransportFact.TlsVersion</c>), so it is off until those facts
    /// exist. See the WP-12-03 handoff for the minimal additive shape.
    /// </remarks>
    public bool TlsConfiguration { get; init; } = false;

    /// <summary>
    /// Security headers that must be present (CAP-D2-113). Defaults follow the
    /// conventional baseline set; <c>x-frame-options</c> is satisfied by a CSP
    /// <c>frame-ancestors</c> directive as well.
    /// </summary>
    public IReadOnlyList<SecurityHeaderRequirement> RequiredHeaders { get; init; } =
    [
        new("strict-transport-security", "Enable HTTP Strict Transport Security with a long max-age."),
        new("content-security-policy", "Deploy a Content Security Policy."),
        new("x-content-type-options", "Set X-Content-Type-Options: nosniff."),
        new("x-frame-options", "Set X-Frame-Options (or a CSP frame-ancestors directive)."),
        new("referrer-policy", "Set a Referrer-Policy."),
        new("permissions-policy", "Set a Permissions-Policy."),
    ];

    /// <summary>
    /// Minimum HSTS max-age (seconds) before the header is reported as weak.
    /// Default 15552000 (180 days), the conventional preload threshold.
    /// </summary>
    public long HstsMinimumMaxAge { get; init; } = 15_552_000;

    /// <summary>
    /// Minimum acceptable TLS version (CAP-D2-118). Defaults to TLS 1.2; TLS 1.0
    /// and 1.1 are reported as weak when a transport observation is available.
    /// </summary>
    public string MinimumTlsVersion { get; init; } = "1.2";

    /// <summary>
    /// Certificate expiry warning window (days). Default 30.
    /// </summary>
    public int CertificateExpiryWarningDays { get; init; } = 30;

    /// <summary>
    /// Response headers whose presence discloses a server/framework version
    /// (CAP-D2-117). Lowercase names.
    /// </summary>
    public IReadOnlyList<string> DisclosureHeaders { get; init; } =
    [
        "server",
        "x-powered-by",
        "x-aspnet-version",
        "x-aspnetmvc-version",
        "x-generator",
    ];

    /// <summary>Default options (every check on, bundled thresholds).</summary>
    public static SecurityRuleOptions Default { get; } = new();

    /// <summary>
    /// Validates the configured bounds. Throws when a threshold is unusable so
    /// composition fails fast rather than silently disabling a check.
    /// </summary>
    public void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(HstsMinimumMaxAge, 0);
        ArgumentOutOfRangeException.ThrowIfLessThan(CertificateExpiryWarningDays, 0);
        if (string.IsNullOrWhiteSpace(MinimumTlsVersion))
        {
            throw new ArgumentException("A minimum TLS version is required.", nameof(MinimumTlsVersion));
        }
    }
}

/// <summary>
/// JSON serializer options shared by the security evidence payloads (camelCase,
/// compact — the finding evidence column is a bounded payload).
/// </summary>
public static class SecurityJson
{
    /// <summary>CamelCase, non-indented options.</summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };
}
