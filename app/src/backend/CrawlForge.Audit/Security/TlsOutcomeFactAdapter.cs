using System.Text.Json;

namespace CrawlForge.Audit.Security;

/// <summary>
/// Adapts the frozen WP-12-A2 TLS-outcome document
/// (<c>url_records.tls_outcome_json</c> / <c>UrlRecordDto.TlsOutcomeJson</c>) onto
/// the dependency-free <see cref="SecurityTransportFact"/> consumption surface
/// (CAP-D2-112 / CAP-D2-118; FS-CRAWL-001 §5.4). WP-12-03 reopen, D-046/D-048.
/// </summary>
/// <remarks>
/// <para>
/// Pure and offline: no project reference beyond Contracts is needed because the
/// outcome document is a frozen camelCase JSON shape (WP-12-A2 handoff §2). The
/// adapter never invents a verdict — an absent, empty or malformed outcome yields
/// <c>null</c> (no fact), so the certificate/TLS checks stay silent
/// (<see cref="CertificateStatus.NotMeasured"/> semantics). A recorded failure
/// (<c>handshakeSucceeded: false</c>) IS a fact and drives the certificate check.
/// </para>
/// <para>
/// <c>tlsVersion</c> arrives as <c>SslProtocol.ToString()</c> (<c>Tls13</c>,
/// <c>Tls12</c>, …); it is mapped onto the numeric string
/// <see cref="SecurityRuleAnalyzer"/> compares against
/// <see cref="SecurityRuleOptions.MinimumTlsVersion"/>. Legacy/unknown tokens map
/// to <c>null</c> so a successful-but-unreadable handshake is reported honestly
/// as <c>measurement = unknown</c> rather than guessed.
/// </para>
/// </remarks>
public static class TlsOutcomeFactAdapter
{
    /// <summary>
    /// Builds the transport fact for one URL from its stored TLS-outcome JSON.
    /// </summary>
    /// <param name="url">The canonical/served URL the outcome belongs to.</param>
    /// <param name="tlsOutcomeJson">The stored outcome document (may be null).</param>
    /// <returns>The fact, or <c>null</c> when no usable observation exists.</returns>
    public static SecurityTransportFact? FromOutcomeJson(string url, string? tlsOutcomeJson)
    {
        if (string.IsNullOrWhiteSpace(tlsOutcomeJson))
        {
            return null;
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(tlsOutcomeJson);
        }
        catch (JsonException)
        {
            return null;
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var scheme = ReadString(root, "scheme") ?? SchemeFromUrl(url);
            var tlsVersion = MapTlsVersion(ReadString(root, "tlsVersion"));
            var certificateStatus = MapCertificateStatus(ReadString(root, "certificateStatus"));
            var subject = ReadString(root, "certificateSubject");
            var issuer = ReadString(root, "certificateIssuer");
            var notAfter = ReadDateTimeOffset(root, "certificateNotAfter");
            var handshakeSucceeded = ReadBoolean(root, "handshakeSucceeded");
            var failure = ReadString(root, "failure");

            return new SecurityTransportFact(
                Url: url,
                Scheme: scheme,
                TlsVersion: tlsVersion,
                CertificateStatus: certificateStatus,
                CertificateSubject: subject,
                CertificateIssuer: issuer,
                CertificateNotAfter: notAfter,
                HandshakeSucceeded: handshakeSucceeded,
                Failure: failure);
        }
    }

    private static string? ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool? ReadBoolean(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null,
        };
    }

    private static DateTimeOffset? ReadDateTimeOffset(JsonElement root, string name)
    {
        var text = ReadString(root, name);
        return text is not null && DateTimeOffset.TryParse(
            text, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.RoundtripKind, out var parsed)
            ? parsed
            : null;
    }

    private static string SchemeFromUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Scheme : "https";

    /// <summary>Maps the frozen certificate-status tokens onto the enum.</summary>
    private static CertificateStatus MapCertificateStatus(string? token) => token switch
    {
        "valid" => CertificateStatus.Valid,
        "invalid" => CertificateStatus.Invalid,
        "expired" => CertificateStatus.Expired,
        "self-signed" => CertificateStatus.SelfSigned,
        "unknown" => CertificateStatus.Unknown,
        _ => CertificateStatus.NotMeasured,
    };

    /// <summary>
    /// Maps <c>SslProtocol.ToString()</c> tokens onto numeric version strings.
    /// Null/legacy/unknown → null (the TLS check reports "unknown" on success).
    /// </summary>
    private static string? MapTlsVersion(string? token) => token switch
    {
        "Tls13" => "1.3",
        "Tls12" => "1.2",
        "Tls11" => "1.1",
        "Tls" => "1.0",
        _ => null,
    };
}
