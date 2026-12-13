using CrawlForge.Audit.Security;
using CrawlForge.Audit.Tests.Security.Support;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.Security;

/// <summary>
/// Unit tests for the site-wide HTTPS-redirect aggregation pass (§7.6), including
/// its stored-facts-only evidence rule and the D-046 gating.
/// </summary>
public sealed class SecuritySiteAnalyzerTests
{
    [Fact]
    public async Task AnalyzeSite_ReportsOneSiteWideFinding_WhenHttpIsServedWithoutUpgrade()
    {
        var stack = new SecuritySqliteStack();
        await stack.InitializeAsync();
        var (auditId, _, _) = await stack.CreateAuditAsync();
        await stack.Urls.CreateAsync(SecurityContexts.Url(0, auditId, "http://target.test/a", SecurityContexts.Timing("http://target.test/a")));
        await stack.Urls.CreateAsync(SecurityContexts.Url(0, auditId, "http://target.test/b", SecurityContexts.Timing("http://target.test/b")));

        var findings = await new SecuritySiteAnalyzer(stack.Urls).AnalyzeSiteAsync(auditId);

        var finding = Assert.Single(findings);
        Assert.Null(finding.UrlId);
        Assert.Equal(SecurityRuleKeys.HttpsUsage, finding.RuleKey);
        using var evidence = System.Text.Json.JsonDocument.Parse(finding.EvidenceJson);
        Assert.Equal(2, evidence.RootElement.GetProperty("affectedCount").GetInt32());
    }

    [Fact]
    public async Task AnalyzeSite_IsSilent_WhenEveryHttpSourceWasUpgraded()
    {
        var stack = new SecuritySqliteStack();
        await stack.InitializeAsync();
        var (auditId, _, _) = await stack.CreateAuditAsync();
        await stack.Urls.CreateAsync(SecurityContexts.Url(0, auditId, "http://target.test/a", SecurityContexts.Timing("https://target.test/a")));
        await stack.Urls.CreateAsync(SecurityContexts.Url(0, auditId, "https://target.test/b", SecurityContexts.Timing("https://target.test/b")));

        Assert.Empty(await new SecuritySiteAnalyzer(stack.Urls).AnalyzeSiteAsync(auditId));
    }

    [Fact]
    public async Task AnalyzeSite_IgnoresUnfetchedUrls()
    {
        var stack = new SecuritySqliteStack();
        await stack.InitializeAsync();
        var (auditId, _, _) = await stack.CreateAuditAsync();
        await stack.Urls.CreateAsync(SecurityContexts.Url(0, auditId, "http://target.test/a", null, statusClass: CrawlStatusClass.NotCrawled, finalStatusCode: null));

        Assert.Empty(await new SecuritySiteAnalyzer(stack.Urls).AnalyzeSiteAsync(auditId));
    }

    [Fact]
    public async Task AnalyzeSite_CanBeDisabledByOption()
    {
        var stack = new SecuritySqliteStack();
        await stack.InitializeAsync();
        var (auditId, _, _) = await stack.CreateAuditAsync();
        await stack.Urls.CreateAsync(SecurityContexts.Url(0, auditId, "http://target.test/a", SecurityContexts.Timing("http://target.test/a")));

        Assert.Empty(await new SecuritySiteAnalyzer(
            stack.Urls,
            SecurityRuleOptions.Default with { HttpsUsage = false }).AnalyzeSiteAsync(auditId));
        Assert.Empty(await new SecuritySiteAnalyzer(
            stack.Urls,
            SecurityRuleOptions.Default with { Enabled = false }).AnalyzeSiteAsync(auditId));
    }

    [Fact]
    public async Task AnalyzeSite_BoundsTheEvidenceSample()
    {
        var stack = new SecuritySqliteStack();
        await stack.InitializeAsync();
        var (auditId, _, _) = await stack.CreateAuditAsync();
        for (var i = 0; i < 80; i++)
        {
            await stack.Urls.CreateAsync(SecurityContexts.Url(0, auditId, $"http://target.test/p{i}", SecurityContexts.Timing($"http://target.test/p{i}")));
        }

        var finding = Assert.Single(await new SecuritySiteAnalyzer(stack.Urls).AnalyzeSiteAsync(auditId));
        using var evidence = System.Text.Json.JsonDocument.Parse(finding.EvidenceJson);
        Assert.Equal(80, evidence.RootElement.GetProperty("affectedCount").GetInt32());
        Assert.Equal(50, evidence.RootElement.GetProperty("urls").GetArrayLength());
    }

    [Fact]
    public async Task AnalyzeSite_PagesThroughTheWholeAudit()
    {
        var stack = new SecuritySqliteStack();
        await stack.InitializeAsync();
        var (auditId, _, _) = await stack.CreateAuditAsync();
        for (var i = 0; i < 1200; i++)
        {
            await stack.Urls.CreateAsync(SecurityContexts.Url(0, auditId, $"http://target.test/p{i}", SecurityContexts.Timing($"http://target.test/p{i}")));
        }

        var finding = Assert.Single(await new SecuritySiteAnalyzer(stack.Urls).AnalyzeSiteAsync(auditId));
        using var evidence = System.Text.Json.JsonDocument.Parse(finding.EvidenceJson);
        Assert.Equal(1200, evidence.RootElement.GetProperty("affectedCount").GetInt32());
    }
}
