using CrawlForge.Audit.Security;
using Xunit;

namespace CrawlForge.Audit.Tests.Security;

/// <summary>
/// Unit tests for the security rule configuration surface (FS-CRAWL-001 §7.1/§7.5:
/// thresholds configurable locally, application defaults from the rule
/// definitions) including the WP-12-03 reopen armed certificate/TLS defaults.
/// </summary>
public sealed class SecurityRuleOptionsTests
{
    [Fact]
    public void Defaults_EnableTheSixImplementableChecks()
    {
        var options = SecurityRuleOptions.Default;
        Assert.True(options.Enabled);
        Assert.True(options.HttpsUsage);
        Assert.True(options.SecurityHeaders);
        Assert.True(options.MixedContent);
        Assert.True(options.CookieAttributes);
        Assert.True(options.InsecureResources);
        Assert.True(options.InformationDisclosure);
    }

    [Fact]
    public void Defaults_ArmCertificateAndTlsAfterTheA2Reopen()
    {
        // WP-12-03 reopen (D-046/D-048): WP-12-A2 (cb35775) landed the TLS fact
        // carrier, so the two fact-driven checks are armed by default. They still
        // stay silent without a real transport observation (NotMeasured).
        Assert.True(SecurityRuleOptions.Default.CertificateValidity);
        Assert.True(SecurityRuleOptions.Default.TlsConfiguration);
    }

    [Fact]
    public void Defaults_CarryTheBundledHeaderBaseline()
    {
        var names = SecurityRuleOptions.Default.RequiredHeaders.Select(header => header.Name).ToArray();
        Assert.Equal(
        [
            "strict-transport-security",
            "content-security-policy",
            "x-content-type-options",
            "x-frame-options",
            "referrer-policy",
            "permissions-policy",
        ], names);
        Assert.All(SecurityRuleOptions.Default.RequiredHeaders, header =>
            Assert.False(string.IsNullOrWhiteSpace(header.Recommendation)));
    }

    [Fact]
    public void Defaults_CarryTheDisclosureHeaderBaseline()
    {
        Assert.Equal(
        [
            "server",
            "x-powered-by",
            "x-aspnet-version",
            "x-aspnetmvc-version",
            "x-generator",
        ],
        SecurityRuleOptions.Default.DisclosureHeaders);
    }

    [Fact]
    public void Defaults_UseConventionalThresholds()
    {
        var options = SecurityRuleOptions.Default;
        Assert.Equal(15_552_000, options.HstsMinimumMaxAge);
        Assert.Equal("1.2", options.MinimumTlsVersion);
        Assert.Equal(30, options.CertificateExpiryWarningDays);
    }

    [Fact]
    public void Validate_AcceptsTheBundledDefaults() => SecurityRuleOptions.Default.Validate();

    [Theory]
    [InlineData(-1, 30, "1.2")]
    [InlineData(15_552_000, -1, "1.2")]
    [InlineData(15_552_000, 30, " ")]
    public void Validate_RejectsUnusableBounds(long maxAge, int expiryDays, string minimumTls)
    {
        var options = SecurityRuleOptions.Default with
        {
            HstsMinimumMaxAge = maxAge,
            CertificateExpiryWarningDays = expiryDays,
            MinimumTlsVersion = minimumTls,
        };
        Assert.ThrowsAny<ArgumentException>(() => options.Validate());
    }

    [Fact]
    public void SecurityJson_UsesCamelCase()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new { CheckName = "https-usage" }, SecurityJson.Options);
        Assert.Contains("\"checkName\"", json, StringComparison.Ordinal);
    }
}
