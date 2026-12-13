namespace CrawlForge.Audit.Security;

/// <summary>
/// One cookie-security observation for the D2 cookie rule (CAP-D2-115; FS-CRAWL-001
/// §7.4 Security &amp; protocol: Secure, HttpOnly, SameSite). Data only — the
/// per-audit cookie jar emits these records and the security family consumes
/// them; the jar never emits findings.
/// </summary>
/// <remarks>
/// Dependency-free by design: the flow-1 jar's observation type
/// (<c>CrawlForge.Crawler.Politeness.CookieSecurityObservation</c>) lives in the
/// Crawler assembly, which the Audit project does not reference (the Audit
/// .csproj is orchestrator-managed). WP-12-17 adapts
/// <c>AuditCookieJar.SecurityObservations</c> onto this shape at the engine's
/// analyze phase; the fields are intentionally identical so the adapter is a
/// verbatim copy.
/// </remarks>
public sealed record CookieSecurityFact(
    string Name,
    string Domain,
    string Path,
    bool Secure,
    bool HttpOnly,
    string? SameSite,
    bool IsSession,
    DateTimeOffset? ExpiresAt,
    string SourceUrl,
    DateTimeOffset ObservedAt);

/// <summary>
/// Certificate validity states for the CAP-D2-112 check.
/// </summary>
public enum CertificateStatus
{
    /// <summary>The certificate chain validated and is within its validity window.</summary>
    Valid = 0,

    /// <summary>The chain failed validation (untrusted issuer, name mismatch, …).</summary>
    Invalid = 1,

    /// <summary>The certificate is expired (or not yet valid).</summary>
    Expired = 2,

    /// <summary>The certificate is self-signed.</summary>
    SelfSigned = 3,

    /// <summary>No certificate observation was recorded.</summary>
    NotMeasured = 4,

    /// <summary>An observation exists but the status could not be classified.</summary>
    Unknown = 5,
}

/// <summary>
/// Transport-level TLS/certificate observation for CAP-D2-112 and CAP-D2-118.
/// </summary>
/// <remarks>
/// <para>
/// <b>WP-12-03 reopen (2026-12-13, D-046/D-048) — fact carrier landed.</b> The
/// serialized WP-12-A2 amendment (commit cb35775) added the additive
/// <c>HttpFetchResult.TlsOutcomeJson</c> / <c>UrlRecordDto.TlsOutcomeJson</c>
/// members and <c>url_records.tls_outcome_json</c> (migration v8), satisfying
/// FS-CRAWL-001 §5.4 ("Recorded per response: … and TLS outcome"). This record
/// is the family's dependency-free consumption surface;
/// <c>TlsOutcomeFactAdapter</c> parses the frozen camelCase outcome document onto
/// it and the engine calls <c>SecurityRuleAnalyzer.AnalyzeTransportAsync</c> per
/// analyzed URL. Absent/malformed outcome → no fact → the checks stay silent
/// (<see cref="CertificateStatus.NotMeasured"/>); a verdict is never invented
/// from the page context.
/// </para>
/// <para>
/// The outcome document (frozen by WP-12-A2 §2): <c>scheme</c>,
/// <c>tlsVersion</c> (<c>SslProtocol.ToString()</c> on success — <c>Tls12</c>/
/// <c>Tls13</c>; null on handshake failure), <c>certificateStatus</c>
/// (<c>valid</c>/<c>invalid</c>/<c>expired</c>/<c>self-signed</c>/<c>unknown</c>),
/// <c>certificateSubject</c>, <c>certificateIssuer</c>, <c>certificateNotAfter</c>
/// (UTC round-trip "O"), <c>handshakeSucceeded</c>, <c>failure</c>. The adapter
/// maps the <c>SslProtocol</c> tokens onto numeric version strings
/// (<c>Tls13</c> → "1.3") so <c>EvaluateTls</c> can compare against
/// <c>SecurityRuleOptions.MinimumTlsVersion</c>.
/// </para>
/// </remarks>
public sealed record SecurityTransportFact(
    string Url,
    string Scheme,
    string? TlsVersion,
    CertificateStatus CertificateStatus,
    string? CertificateSubject,
    string? CertificateIssuer,
    DateTimeOffset? CertificateNotAfter,
    bool? HandshakeSucceeded,
    string? Failure);

/// <summary>
/// The kind of subresource a reference points at (drives active/passive mixed
/// content severity).
/// </summary>
public enum SecurityResourceKind
{
    /// <summary>Raster/vector image.</summary>
    Image = 0,

    /// <summary>Script.</summary>
    Script = 1,

    /// <summary>Stylesheet.</summary>
    StyleSheet = 2,

    /// <summary>Embedded frame.</summary>
    Frame = 3,

    /// <summary>Audio/video/track media.</summary>
    Media = 4,

    /// <summary>Object/embed plugin content.</summary>
    Object = 5,

    /// <summary>Form submission target.</summary>
    FormAction = 6,

    /// <summary>Icon.</summary>
    Icon = 7,

    /// <summary>Preconnect/dns-prefetch hint.</summary>
    Prefetch = 8,

    /// <summary>Other or unknown resource.</summary>
    Other = 9,
}

/// <summary>
/// Whether a resource is active (executed/embedded by the browser, blocked as
/// mixed content) or passive (downloaded, typically warned only).
/// </summary>
public enum SecurityResourceContext
{
    /// <summary>Passive content (image, media, icon, font, prefetch).</summary>
    Passive = 0,

    /// <summary>Active content (script, frame, stylesheet, object, form action).</summary>
    Active = 1,
}

/// <summary>
/// One subresource reference declared by the document, before URL resolution.
/// </summary>
public sealed record SecurityResourceReference(
    string Tag,
    string Attribute,
    string RawValue,
    SecurityResourceKind Kind,
    SecurityResourceContext Context);
