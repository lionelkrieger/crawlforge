using System.Text.Json;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Audit.Security;
using CrawlForge.Audit.Tests.Security.Support;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.Security;

/// <summary>
/// Unit tests for the per-URL security rule family: option gating, rule keys,
/// severities, evidence shape, deduplication and the D-046 dormancy guarantee.
/// </summary>
public sealed class SecurityRuleAnalyzerTests
{
    private const string HttpsPage = """
        <html lang="en"><head><title>Analyzer</title></head><body><h1>Analyzer</h1></body></html>
        """;

    private static PageAuditContext Context(
        string html,
        string url = "https://target.test/",
        string? timingJson = null,
        IReadOnlyDictionary<string, string>? headers = null) =>
        SecurityContexts.Create(
            html: html,
            url: SecurityContexts.Url(1, 100, url, timingJson),
            fetch: SecurityContexts.Fetch(finalUrl: url, headers: headers));

    [Fact]
    public void SupportedRuleKeys_AreTheFrozenEight()
    {
        var keys = new SecurityRuleAnalyzer().SupportedRuleKeys;
        Assert.Equal(
        [
            SecurityRuleKeys.HttpsUsage,
            SecurityRuleKeys.CertificateValidity,
            SecurityRuleKeys.SecurityHeaders,
            SecurityRuleKeys.MixedContent,
            SecurityRuleKeys.CookieAttributes,
            SecurityRuleKeys.InsecureResource,
            SecurityRuleKeys.InformationDisclosure,
            SecurityRuleKeys.TlsConfiguration,
        ], keys);
    }

    [Fact]
    public async Task DisabledFamily_ProducesNothing()
    {
        var analyzer = new SecurityRuleAnalyzer(SecurityRuleOptions.Default with { Enabled = false });
        var findings = await analyzer.AnalyzeAsync(Context(HttpsPage));
        Assert.Empty(findings);
    }

    [Fact]
    public async Task NonHttpsPage_ReportsHttpsUsageWarning()
    {
        var findings = await new SecurityRuleAnalyzer().AnalyzeAsync(
            Context(HttpsPage, url: "http://target.test/", timingJson: SecurityContexts.Timing("http://target.test/")));

        var finding = Assert.Single(findings, draft => draft.RuleKey == SecurityRuleKeys.HttpsUsage);
        Assert.Equal(FindingSeverity.Warning, finding.Severity);
        Assert.Equal(AuditCategory.SecurityAndProtocol, finding.Category);
        using var evidence = JsonDocument.Parse(finding.EvidenceJson);
        Assert.Equal("https-usage", evidence.RootElement.GetProperty("check").GetString());
        Assert.Equal("http", evidence.RootElement.GetProperty("scheme").GetString());
    }

    [Fact]
    public async Task ServedUrlComesFromTheRecordedFetchOutcome_NotTheSourceUrl()
    {
        // Source URL http, recorded final URL https → served over HTTPS.
        var findings = await new SecurityRuleAnalyzer().AnalyzeAsync(
            Context(HttpsPage, url: "http://target.test/", timingJson: SecurityContexts.Timing("https://target.test/")));
        Assert.DoesNotContain(findings, draft => draft.RuleKey == SecurityRuleKeys.HttpsUsage);

        // Source URL https, recorded final URL http (downgrade) → served over HTTP.
        var downgrade = await new SecurityRuleAnalyzer().AnalyzeAsync(
            Context(HttpsPage, url: "https://target.test/", timingJson: SecurityContexts.Timing("http://target.test/")));
        var finding = Assert.Single(downgrade, draft => draft.RuleKey == SecurityRuleKeys.HttpsUsage);
        using var evidence = JsonDocument.Parse(finding.EvidenceJson);
        Assert.Equal("http://target.test/", evidence.RootElement.GetProperty("url").GetString());
    }

    [Fact]
    public async Task CompleteHeaderSet_IsSilent_AndHstsWeaknessIsReported()
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["strict-transport-security"] = "max-age=15552000",
            ["content-security-policy"] = "default-src 'self'",
            ["x-content-type-options"] = "nosniff",
            ["x-frame-options"] = "DENY",
            ["referrer-policy"] = "strict-origin",
            ["permissions-policy"] = "geolocation=()",
        };
        var clean = await new SecurityRuleAnalyzer().AnalyzeAsync(Context(HttpsPage, headers: headers));
        Assert.DoesNotContain(clean, draft => draft.RuleKey == SecurityRuleKeys.SecurityHeaders);

        // CSP frame-ancestors satisfies the clickjacking requirement on its own.
        var cspOnly = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["strict-transport-security"] = "max-age=15552000",
            ["content-security-policy"] = "frame-ancestors 'none'",
            ["x-content-type-options"] = "nosniff",
            ["referrer-policy"] = "strict-origin",
            ["permissions-policy"] = "geolocation=()",
        };
        var cspFindings = await new SecurityRuleAnalyzer().AnalyzeAsync(Context(HttpsPage, headers: cspOnly));
        Assert.DoesNotContain(cspFindings, draft => draft.RuleKey == SecurityRuleKeys.SecurityHeaders);

        var weak = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["strict-transport-security"] = "max-age=0",
            ["content-security-policy"] = "default-src 'self'",
            ["x-content-type-options"] = "sniff",
            ["x-frame-options"] = "",
            ["referrer-policy"] = "strict-origin",
            ["permissions-policy"] = "geolocation=()",
        };
        var weakFindings = await new SecurityRuleAnalyzer().AnalyzeAsync(Context(HttpsPage, headers: weak));
        var header = Assert.Single(weakFindings, draft => draft.RuleKey == SecurityRuleKeys.SecurityHeaders);
        using var evidence = JsonDocument.Parse(header.EvidenceJson);
        var weakHeaders = evidence.RootElement.GetProperty("weak").EnumerateArray().ToArray();
        Assert.Equal(3, weakHeaders.Length);
    }

    [Fact]
    public async Task Hsts_IsNotRequiredOnPlainHttpPages()
    {
        var findings = await new SecurityRuleAnalyzer().AnalyzeAsync(
            Context(HttpsPage, url: "http://target.test/", timingJson: SecurityContexts.Timing("http://target.test/")));
        var header = findings.SingleOrDefault(draft => draft.RuleKey == SecurityRuleKeys.SecurityHeaders);
        if (header is not null)
        {
            using var evidence = JsonDocument.Parse(header.EvidenceJson);
            var missing = evidence.RootElement.GetProperty("missing").EnumerateArray().Select(e => e.GetString()).ToArray();
            Assert.DoesNotContain("strict-transport-security", missing);
        }
    }

    [Fact]
    public async Task Disclosure_FromDirectoryListingTitle_AndVerboseErrorPage()
    {
        const string listing = """
            <html lang="en"><head><title>Index of /files</title></head><body><h1>Index of /files</h1></body></html>
            """;
        var findings = await new SecurityRuleAnalyzer().AnalyzeAsync(Context(listing));
        var directory = Assert.Single(findings, draft => draft.RuleKey == SecurityRuleKeys.InformationDisclosure);
        using var directoryEvidence = JsonDocument.Parse(directory.EvidenceJson);
        Assert.Equal("directory-listing", directoryEvidence.RootElement.GetProperty("kind").GetString());

        const string verbose = """
            <html lang="en"><head><title>Server Error in '/app'</title></head>
            <body><h1>Server Error in '/app'.</h1><p>Exception Details: System.NullReferenceException</p>
            <pre>StackTrace: at Foo()</pre></body></html>
            """;
        var context = SecurityContexts.Create(
            html: verbose,
            url: SecurityContexts.Url(1, 100, "https://target.test/", null, finalStatusCode: 500),
            fetch: SecurityContexts.Fetch());
        var errorFindings = await new SecurityRuleAnalyzer().AnalyzeAsync(context);
        var verboseFindings = errorFindings
            .Where(draft => draft.RuleKey == SecurityRuleKeys.InformationDisclosure)
            .ToArray();
        Assert.NotEmpty(verboseFindings);
        Assert.All(verboseFindings, draft =>
        {
            using var evidence = JsonDocument.Parse(draft.EvidenceJson);
            Assert.Equal("verbose-error", evidence.RootElement.GetProperty("kind").GetString());
            Assert.Equal(500, evidence.RootElement.GetProperty("statusCode").GetInt32());
        });
    }

    [Fact]
    public async Task MixedContent_DeduplicatesByResolvedUrlTagAndAttribute()
    {
        const string html = """
            <html lang="en"><head><title>Mixed</title></head><body>
              <h1>Mixed</h1>
              <img src="http://cdn.test/a.png" alt="a">
              <img src="http://cdn.test/a.png" alt="a again">
              <script src="http://cdn.test/a.png"></script>
            </body></html>
            """;
        var findings = await new SecurityRuleAnalyzer().AnalyzeAsync(Context(html));
        var mixed = findings.Where(draft => draft.RuleKey == SecurityRuleKeys.MixedContent).ToArray();
        Assert.Equal(2, mixed.Length);
        Assert.Contains(mixed, draft => draft.Severity == FindingSeverity.Error);
        Assert.Contains(mixed, draft => draft.Severity == FindingSeverity.Warning);
    }

    [Fact]
    public async Task ProtocolRelativeAndRelativeReferences_InheritThePageScheme()
    {
        const string html = """
            <html lang="en"><head><title>Relative</title></head><body>
              <h1>Relative</h1>
              <img src="//cdn.test/a.png" alt="protocol relative">
              <img src="/local.png" alt="relative">
              <a href="http://cdn.test/page">navigation</a>
            </body></html>
            """;
        var findings = await new SecurityRuleAnalyzer().AnalyzeAsync(Context(html));
        Assert.DoesNotContain(findings, draft => draft.RuleKey == SecurityRuleKeys.MixedContent);
        Assert.DoesNotContain(findings, draft => draft.RuleKey == SecurityRuleKeys.InsecureResource);
    }

    [Fact]
    public async Task InsecureExternalResource_IgnoresSameHostReferences()
    {
        const string html = """
            <html lang="en"><head><title>External</title></head><body>
              <h1>External</h1>
              <img src="http://cdn.test/a.png" alt="external">
              <img src="http://target.test/b.png" alt="same host">
            </body></html>
            """;
        var findings = await new SecurityRuleAnalyzer().AnalyzeAsync(
            Context(html, url: "http://target.test/", timingJson: SecurityContexts.Timing("http://target.test/")));
        var insecure = Assert.Single(findings, draft => draft.RuleKey == SecurityRuleKeys.InsecureResource);
        using var evidence = JsonDocument.Parse(insecure.EvidenceJson);
        Assert.Equal("cdn.test", evidence.RootElement.GetProperty("host").GetString());
    }

    [Fact]
    public void CookieAttributes_DeduplicatesByScope_AndLatestObservationWins()
    {
        var insecureAt9 = new CookieSecurityFact("a", "target.test", "/", false, false, null, true, null, "https://target.test/", DateTimeOffset.Parse("2026-12-13T09:00:00Z"));
        var cleanAt10 = insecureAt9 with { Secure = true, HttpOnly = true, SameSite = "Lax", ObservedAt = DateTimeOffset.Parse("2026-12-13T10:00:00Z") };
        var insecureAt11 = cleanAt10 with { Secure = false, HttpOnly = false, SameSite = null, ObservedAt = DateTimeOffset.Parse("2026-12-13T11:00:00Z") };

        // The latest observation wins, independent of enumeration order.
        Assert.Empty(new SecurityRuleAnalyzer().AnalyzeCookies(1, [insecureAt9, cleanAt10]));
        Assert.Empty(new SecurityRuleAnalyzer().AnalyzeCookies(1, [cleanAt10, insecureAt9]));

        // A newer insecure observation is reported; the earlier clean one does
        // not mask it.
        var finding = Assert.Single(new SecurityRuleAnalyzer().AnalyzeCookies(1, [cleanAt10, insecureAt11]));
        using var evidence = JsonDocument.Parse(finding.EvidenceJson);
        Assert.Equal("secure", evidence.RootElement.GetProperty("issues").EnumerateArray().First().GetString());
    }

    [Fact]
    public void CookieAttributes_SameSiteNoneWithoutSecure_IsAnIssue()
    {
        var fact = new CookieSecurityFact("a", "target.test", "/", false, true, "None", true, null, "https://target.test/", DateTimeOffset.Parse("2026-12-13T10:00:00Z"));
        var finding = Assert.Single(new SecurityRuleAnalyzer().AnalyzeCookies(1, [fact]));
        using var evidence = JsonDocument.Parse(finding.EvidenceJson);
        var issues = evidence.RootElement.GetProperty("issues").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.Equal(new[] { "secure", "samesite-none-without-secure" }, issues);
    }

    [Fact]
    public void CookieAttributes_CanBeDisabledByOption()
    {
        var fact = new CookieSecurityFact("a", "target.test", "/", false, false, null, true, null, "https://target.test/", DateTimeOffset.Parse("2026-12-13T10:00:00Z"));
        var analyzer = new SecurityRuleAnalyzer(SecurityRuleOptions.Default with { CookieAttributes = false });
        Assert.Empty(analyzer.AnalyzeCookies(1, [fact]));
    }

    [Fact]
    public async Task AnalyzeAsync_HonorsCancellation()
    {
        var analyzer = new SecurityRuleAnalyzer();
        var context = Context(HttpsPage);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => analyzer.AnalyzeAsync(context, cancelled.Token));
    }
}
