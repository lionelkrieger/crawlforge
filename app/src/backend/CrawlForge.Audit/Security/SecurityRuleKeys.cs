namespace CrawlForge.Audit.Security;

/// <summary>
/// Stable security finding rule keys (FS-CRAWL-001 §7.4 Security &amp; protocol
/// row as amended by CR-017/D-017; CAP-D2-111…CAP-D2-118). Keys are
/// additive-only: existing keys are never repurposed. Every finding of this
/// family carries <see cref="Contracts.Enums.AuditCategory.SecurityAndProtocol"/>
/// (the locked WP-10-A1 category member).
/// </summary>
/// <remarks>
/// These are builder-local constants, following the WP-11-A1 precedent: the
/// strings are frozen here and are promoted verbatim into
/// <c>Contracts.Constants.FindingRuleKeys</c> by a serialized additive contract
/// amendment (the phase-12 plan's WP-12-A1 note: "delivered the key and wire
/// shape, but Audit is outside its owned_paths"). <c>security.cookie-attributes</c>
/// is already consumed by the scoring wire-conformance test
/// (<c>AuditScoreWireConformanceTests</c>), so its spelling is fixed.
/// <para>
/// <b>D-046 (2026-12-13):</b> <see cref="CertificateValidity"/> and
/// <see cref="TlsConfiguration"/> are retained in the vocabulary (the workbook's
/// contract_tests payload names them) but their evaluators are dormant behind
/// options that default to <c>false</c>; they are armed by the WP-12-A2 reopen.
/// No other key may be added or repurposed without an additive amendment.
/// </para>
/// </remarks>
public static class SecurityRuleKeys
{
    /// <summary>A page is served over insecure HTTP (CAP-D2-111).</summary>
    public const string HttpsUsage = "security.https";

    /// <summary>Certificate validity could not be established or is invalid
    /// (CAP-D2-112).</summary>
    public const string CertificateValidity = "security.certificate";

    /// <summary>Missing or weak HTTP security headers (CAP-D2-113).</summary>
    public const string SecurityHeaders = "security.headers";

    /// <summary>An HTTPS-served page references an insecure resource (CAP-D2-114).</summary>
    public const string MixedContent = "security.mixed-content";

    /// <summary>A cookie was set without the Secure, HttpOnly or SameSite
    /// attribute (CAP-D2-115).</summary>
    public const string CookieAttributes = "security.cookie-attributes";

    /// <summary>An insecure external resource is referenced (CAP-D2-116).</summary>
    public const string InsecureResource = "security.insecure-resource";

    /// <summary>Server/framework version disclosure or a directory listing /
    /// verbose error page (CAP-D2-117).</summary>
    public const string InformationDisclosure = "security.disclosure";

    /// <summary>Weak TLS configuration (CAP-D2-118).</summary>
    public const string TlsConfiguration = "security.tls";
}
