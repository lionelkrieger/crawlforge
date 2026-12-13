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
/// <b>D-046 (2026-12-13) — BLOCKED-ON-CONTRACT.</b> The locked
/// <c>HttpFetchResult</c>/<c>UrlRecordDto</c> carry no TLS outcome member
/// (FS-CRAWL-001 §5.4 requires one: "Recorded per response: … and TLS
/// outcome"). This fact is the family's consumption surface; until an additive
/// contract member lands (WP-12-A2) the engine supplies no facts, the two
/// options stay <c>false</c>, and the evaluators are dormant — no certificate or
/// TLS finding can be produced from the page context.
/// </para>
/// <para>
/// Blocker evidence for the handoff: architecture
/// <c>03-crawl-engine\02-frontier-fetching-and-waf.md</c> §5.4 mandates
/// TLS-outcome recording; <c>HttpFetchResult</c> (Contracts\Crawl\
/// FetchingContracts.cs) has no TLS member and <c>url_records</c> has no JSON
/// carrier. Proposed minimal additive shape:
/// <c>HttpFetchResult.TlsOutcomeJson</c> (string?) and
/// <c>url_records.tls_outcome_json</c> (migration v8, nullable), carried to the
/// URL-detail wire as <c>UrlRecordDto.TlsOutcomeJson</c>; producer note —
/// <c>HttpClientHandler</c> → <c>SocketsHttpHandler</c> TLS capture.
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
