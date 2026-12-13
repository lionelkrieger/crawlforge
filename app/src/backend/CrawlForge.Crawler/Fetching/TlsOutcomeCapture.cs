using System.Collections.Concurrent;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace CrawlForge.Crawler.Fetching;

/// <summary>
/// TLS outcome of one HTTPS handshake (FS-CRAWL-001 §5.4, WP-12-A2/D-046).
/// Serialized as the camelCase JSON document carried by
/// <c>HttpFetchResult.TlsOutcomeJson</c> → <c>url_records.tls_outcome_json</c> →
/// the URL-detail wire <c>tlsOutcome</c> member. The certificate-status tokens
/// mirror the Audit security family's <c>CertificateStatus</c> vocabulary
/// (valid / invalid / expired / self-signed / unknown) without a project
/// reference — the WP-12-03 reopen maps the strings onto its enum.
/// </summary>
/// <param name="Scheme">URL scheme of the observed endpoint (https).</param>
/// <param name="TlsVersion">Negotiated protocol (e.g. Tls12, Tls13); null on handshake failure.</param>
/// <param name="CertificateStatus">Certificate classification token.</param>
/// <param name="CertificateSubject">Leaf certificate subject, when observed.</param>
/// <param name="CertificateIssuer">Leaf certificate issuer, when observed.</param>
/// <param name="CertificateNotAfter">Leaf certificate expiry (UTC round-trip), when observed.</param>
/// <param name="HandshakeSucceeded">Whether the TLS handshake completed.</param>
/// <param name="Failure">Handshake error message; null on success.</param>
public sealed record TlsOutcome(
    string Scheme,
    string? TlsVersion,
    string CertificateStatus,
    string? CertificateSubject,
    string? CertificateIssuer,
    string? CertificateNotAfter,
    bool HandshakeSucceeded,
    string? Failure);

/// <summary>
/// Per-endpoint TLS outcome store fed by the capture transport's connect
/// callback (<see cref="CrawlTargetTransportFactory.CreateWithTlsCapture"/>).
/// Outcomes are keyed by host:port because the capture transport pools connections:
/// a reused pooled connection performs no new handshake, and the last observed
/// outcome for the endpoint remains the correct fact for the response. The
/// fetcher reads the outcome for the final hop; the execution engine reads it
/// for permanent TLS failures (§5.4 stores the classification with the URL
/// record) through the same <see cref="GetOutcomeJson"/> lookup.
/// </summary>
public sealed class TlsOutcomeRecorder
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly ConcurrentDictionary<string, string> _outcomes = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Returns the recorded TLS outcome JSON for a URL, or null when the URL
    /// is not HTTPS or no handshake was observed for its endpoint.
    /// </summary>
    /// <param name="url">Absolute URL of the fetched (or failed) request.</param>
    /// <returns>The camelCase outcome document, or null.</returns>
    public string? GetOutcomeJson(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
        && string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase)
        && _outcomes.TryGetValue(AuthorityKey(uri), out string? json)
            ? json
            : null;

    internal static string AuthorityKey(Uri uri) => $"{uri.Host}:{uri.Port}";

    internal void Record(Uri uri, TlsOutcome outcome) =>
        _outcomes[AuthorityKey(uri)] = JsonSerializer.Serialize(outcome, JsonOptions);

    internal static TlsOutcome FromHandshake(SslStream sslStream, Uri uri, AuthenticationException? failure)
    {
        // On Windows the RemoteCertificate getter rethrows the validation
        // error after a failed handshake; certificate facts are then unknown.
        X509Certificate2? certificate = null;
        try
        {
            certificate = sslStream.RemoteCertificate as X509Certificate2;
        }
        catch (AuthenticationException)
        {
        }

        string status = ClassifyCertificate(certificate);
        return new TlsOutcome(
            Scheme: "https",
            TlsVersion: failure is null ? sslStream.SslProtocol.ToString() : null,
            CertificateStatus: status,
            CertificateSubject: certificate?.Subject,
            CertificateIssuer: certificate?.Issuer,
            CertificateNotAfter: certificate?.NotAfter.ToUniversalTime().ToString("O"),
            HandshakeSucceeded: failure is null,
            Failure: failure?.Message);
    }

    /// <summary>
    /// Local certificate classification only — the handshake's own validation
    /// is untouched. Revocation checking is off so classification never adds
    /// network traffic (the audit's only outbound scope is the crawl target).
    /// </summary>
    private static string ClassifyCertificate(X509Certificate2? certificate)
    {
        if (certificate is null)
        {
            return "unknown";
        }

        using var chain = new X509Chain();
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        if (chain.Build(certificate))
        {
            return "valid";
        }

        foreach (X509ChainStatus status in chain.ChainStatus)
        {
            if (status.Status == X509ChainStatusFlags.NotTimeValid)
            {
                return "expired";
            }
        }

        foreach (X509ChainStatus status in chain.ChainStatus)
        {
            if (status.Status == X509ChainStatusFlags.UntrustedRoot
                && string.Equals(certificate.Subject, certificate.Issuer, StringComparison.Ordinal))
            {
                return "self-signed";
            }
        }

        return "invalid";
    }
}