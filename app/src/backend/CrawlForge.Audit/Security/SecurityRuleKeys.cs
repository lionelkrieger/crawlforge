using CrawlForge.Contracts.Constants;

namespace CrawlForge.Audit.Security;

/// <summary>
/// Stable security finding rule keys (FS-CRAWL-001 §7.4 Security &amp; protocol
/// row as amended by CR-017/D-017; CAP-D2-111…CAP-D2-118). Keys are
/// additive-only: existing keys are never repurposed. Every finding of this
/// family carries <see cref="Contracts.Enums.AuditCategory.SecurityAndProtocol"/>
/// (the locked WP-10-A1 category member).
/// </summary>
/// <remarks>
/// <para>
/// <b>WP-12-03 reopen (2026-12-13, D-046/D-048).</b> The eight constants are now
/// <em>delegated</em> to the promoted
/// <see cref="Contracts.Constants.FindingRuleKeys"/> members landed by the
/// serialized WP-12-A2 amendment (commit cb35775). The member names are kept so
/// every existing call site is unchanged; the strings are frozen on both sides
/// and parity-locked (<c>AuditScoreWireConformanceTests</c> consumes
/// <c>security.cookie-attributes</c>). The former builder-local literals and the
/// D-046 dormancy remark are removed: the certificate/TLS evaluators are armed
/// (see <see cref="SecurityRuleOptions.CertificateValidity"/>).
/// </para>
/// <para>
/// No key may be added or repurposed without an additive amendment.
/// </para>
/// </remarks>
public static class SecurityRuleKeys
{
    /// <summary>A page is served over insecure HTTP (CAP-D2-111).</summary>
    public const string HttpsUsage = FindingRuleKeys.SecurityHttpsUsage;

    /// <summary>Certificate validity could not be established or is invalid
    /// (CAP-D2-112).</summary>
    public const string CertificateValidity = FindingRuleKeys.SecurityCertificateValidity;

    /// <summary>Missing or weak HTTP security headers (CAP-D2-113).</summary>
    public const string SecurityHeaders = FindingRuleKeys.SecurityHeaders;

    /// <summary>An HTTPS-served page references an insecure resource (CAP-D2-114).</summary>
    public const string MixedContent = FindingRuleKeys.SecurityMixedContent;

    /// <summary>A cookie was set without the Secure, HttpOnly or SameSite
    /// attribute (CAP-D2-115).</summary>
    public const string CookieAttributes = FindingRuleKeys.SecurityCookieAttributes;

    /// <summary>An insecure external resource is referenced (CAP-D2-116).</summary>
    public const string InsecureResource = FindingRuleKeys.SecurityInsecureResource;

    /// <summary>Server/framework version disclosure or a directory listing /
    /// verbose error page (CAP-D2-117).</summary>
    public const string InformationDisclosure = FindingRuleKeys.SecurityInformationDisclosure;

    /// <summary>Weak TLS configuration (CAP-D2-118).</summary>
    public const string TlsConfiguration = FindingRuleKeys.SecurityTlsConfiguration;
}
