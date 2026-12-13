using CrawlForge.Audit.Security;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.Security;

/// <summary>
/// WP-12-03 reopen (D-046/D-048): the frozen WP-12-A2 TLS-outcome document maps
/// onto the dependency-free <see cref="SecurityTransportFact"/> consumption
/// surface, and the mapped fact drives the real certificate/TLS evaluators.
/// Absent/malformed outcomes yield no fact (the checks stay silent).
/// </summary>
public sealed class TlsOutcomeFactAdapterTests
{
    private const string ValidOutcome = """
        {"scheme":"https","tlsVersion":"Tls13","certificateStatus":"self-signed","certificateSubject":"CN=localhost","certificateIssuer":"CN=localhost","certificateNotAfter":"2026-12-14T10:00:00.0000000Z","handshakeSucceeded":true,"failure":null}
        """;

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AbsentOutcome_YieldsNoFact(string? json) =>
        Assert.Null(TlsOutcomeFactAdapter.FromOutcomeJson("https://target.test/", json));

    [Theory]
    [InlineData("{not json")]
    [InlineData("[]")]
    [InlineData("\"a string\"")]
    public void MalformedOrNonObjectOutcome_YieldsNoFact(string json) =>
        Assert.Null(TlsOutcomeFactAdapter.FromOutcomeJson("https://target.test/", json));

    [Fact]
    public void ValidOutcome_MapsEveryMember()
    {
        var fact = TlsOutcomeFactAdapter.FromOutcomeJson("https://localhost/", ValidOutcome);

        Assert.NotNull(fact);
        Assert.Equal("https://localhost/", fact!.Url);
        Assert.Equal("https", fact.Scheme);
        Assert.Equal("1.3", fact.TlsVersion);           // Tls13 -> numeric
        Assert.Equal(CertificateStatus.SelfSigned, fact.CertificateStatus);
        Assert.Equal("CN=localhost", fact.CertificateSubject);
        Assert.Equal("CN=localhost", fact.CertificateIssuer);
        Assert.Equal(DateTimeOffset.Parse("2026-12-14T10:00:00.0000000Z"), fact.CertificateNotAfter);
        Assert.True(fact.HandshakeSucceeded);
        Assert.Null(fact.Failure);
    }

    [Theory]
    [InlineData("valid", CertificateStatus.Valid)]
    [InlineData("invalid", CertificateStatus.Invalid)]
    [InlineData("expired", CertificateStatus.Expired)]
    [InlineData("self-signed", CertificateStatus.SelfSigned)]
    [InlineData("unknown", CertificateStatus.Unknown)]
    public void CertificateStatusTokens_MapOntoTheEnum(string token, CertificateStatus expected)
    {
        var json = $$"""{"certificateStatus":"{{token}}"}""";
        var fact = TlsOutcomeFactAdapter.FromOutcomeJson("https://target.test/", json);
        Assert.Equal(expected, fact!.CertificateStatus);
    }

    [Fact]
    public void AbsentCertificateStatus_IsNotMeasured()
    {
        var fact = TlsOutcomeFactAdapter.FromOutcomeJson("https://target.test/", """{"scheme":"https"}""");
        Assert.Equal(CertificateStatus.NotMeasured, fact!.CertificateStatus);
    }

    [Theory]
    [InlineData("Tls13", "1.3")]
    [InlineData("Tls12", "1.2")]
    [InlineData("Tls11", "1.1")]
    [InlineData("Tls", "1.0")]
    [InlineData("Ssl3", null)]
    [InlineData("None", null)]
    public void TlsVersionTokens_MapOntoNumericStrings(string token, string? expected)
    {
        var json = $$"""{"tlsVersion":"{{token}}","handshakeSucceeded":true}""";
        var fact = TlsOutcomeFactAdapter.FromOutcomeJson("https://target.test/", json);
        Assert.Equal(expected, fact!.TlsVersion);
    }

    [Fact]
    public void FailureOutcome_IsAFactWithHandshakeFalse()
    {
        const string json = """
            {"scheme":"https","tlsVersion":null,"certificateStatus":"unknown","certificateSubject":null,"certificateIssuer":null,"certificateNotAfter":null,"handshakeSucceeded":false,"failure":"The remote certificate is invalid according to the validation procedure."}
            """;
        var fact = TlsOutcomeFactAdapter.FromOutcomeJson("https://target.test/", json);

        Assert.NotNull(fact);
        Assert.False(fact!.HandshakeSucceeded);
        Assert.Equal(CertificateStatus.Unknown, fact.CertificateStatus);
        Assert.Null(fact.TlsVersion);
        Assert.Contains("remote certificate", fact.Failure);
    }

    [Fact]
    public async Task MappedSelfSignedFact_FiresTheCertificateCheck()
    {
        // Real producer shape -> real adapter -> real evaluator: a self-signed
        // certificate is an Error, and Tls13 is above the floor (no TLS finding).
        var fact = TlsOutcomeFactAdapter.FromOutcomeJson("https://localhost/", ValidOutcome)!;
        var drafts = await new SecurityRuleAnalyzer().AnalyzeTransportAsync(7, [fact]);

        var certificate = Assert.Single(drafts, d => d.RuleKey == SecurityRuleKeys.CertificateValidity);
        Assert.Equal(FindingSeverity.Error, certificate.Severity);
        Assert.Equal(7, certificate.UrlId);
        Assert.DoesNotContain(drafts, d => d.RuleKey == SecurityRuleKeys.TlsConfiguration);
    }

    [Fact]
    public async Task MappedWeakTlsFact_FiresTheTlsCheck()
    {
        const string json = """
            {"scheme":"https","tlsVersion":"Tls11","certificateStatus":"valid","handshakeSucceeded":true,"failure":null}
            """;
        var fact = TlsOutcomeFactAdapter.FromOutcomeJson("https://target.test/", json)!;
        var drafts = await new SecurityRuleAnalyzer().AnalyzeTransportAsync(9, [fact]);

        var tls = Assert.Single(drafts, d => d.RuleKey == SecurityRuleKeys.TlsConfiguration);
        Assert.Equal(FindingSeverity.Warning, tls.Severity);
        Assert.DoesNotContain(drafts, d => d.RuleKey == SecurityRuleKeys.CertificateValidity);
    }
}
