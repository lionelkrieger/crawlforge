using CrawlForge.Contracts.Enums;
using CrawlForge.Crawler.Rendering.ClickDiscovery;
using Xunit;

namespace CrawlForge.Crawler.Tests.ClickDiscovery;

/// <summary>
/// Click-discovery engine conformance (FS-CRAWL-001 §5.6.4; WP-11-02 contract_tests:
/// "discovered-by-click URL rows (discovery source click) + non-crawlable navigation
/// inventory rows"). Drives the REAL engine against a scripted live page modelling
/// the fixture SPA shell (data-route buttons + role=link span + a Logout control).
/// </summary>
public sealed class ClickDiscoveryConformanceTests
{
    private const string Host = "http://127.0.0.1:47311";

    private static ScriptedClickPage SpaShell()
    {
        var page = new ScriptedClickPage { CurrentUrl = Host + "/spa/" };
        page.AddCandidate("button", "nav-markets", "", "", "Markets", "/spa/markets", "", "#nav-markets", "button||Markets|/spa/markets|");
        page.AddCandidate("button", "nav-promos", "", "", "Promotions", "/spa/promotions", "", "#nav-promos", "button||Promotions|/spa/promotions|");
        page.AddCandidate("span", "nav-results", "link", "", "Results", "/spa/results", "", "#nav-results", "span|link|Results|/spa/results|");
        page.AddCandidate("button", "nav-logout", "", "", "Logout", "", "", "#nav-logout", "button||Logout||");
        page.Outcomes["#nav-markets"] = new ClickOutcome(NewUrl: Host + "/spa/markets");
        page.Outcomes["#nav-promos"] = new ClickOutcome(NewUrl: Host + "/spa/promotions");
        page.Outcomes["#nav-results"] = new ClickOutcome(NewUrl: Host + "/spa/results");
        return page;
    }

    private static ClickDiscoverySettings Enabled(int budget = 12) =>
        new() { Enabled = true, PerPageClickBudget = budget };

    [Fact]
    public async Task DiscoveryOn_ThreeSpaRoutes_DiscoveredByClick()
    {
        var page = SpaShell();
        var engine = new ClickDiscoveryEngine();

        var result = await engine.RunAsync(page, Host + "/spa/", Enabled(), new ClickDiscoveryDedup());

        Assert.Equal(3, result.DiscoveredRoutes.Count);
        Assert.Contains(result.DiscoveredRoutes, r => r.Url == Host + "/spa/markets");
        Assert.Contains(result.DiscoveredRoutes, r => r.Url == Host + "/spa/promotions");
        Assert.Contains(result.DiscoveredRoutes, r => r.Url == Host + "/spa/results");
        Assert.All(result.DiscoveredRoutes, r => Assert.Equal(DiscoverySource.Click, r.Source));
        Assert.All(result.DiscoveredRoutes, r => Assert.False(string.IsNullOrEmpty(r.Control)));
        Assert.Equal(3, result.ClicksTriggered);
        // Layer 2 gate active before clicking.
        Assert.True(page.GateEnabled);
    }

    [Fact]
    public async Task DiscoveryOn_LogoutControl_NeverTriggered_AndInventoried()
    {
        var page = SpaShell();
        var engine = new ClickDiscoveryEngine();

        var result = await engine.RunAsync(page, Host + "/spa/", Enabled(), new ClickDiscoveryDedup());

        Assert.DoesNotContain("#nav-logout", page.ClickedSelectors);
        Assert.Contains(result.NeverTriggeredDestructive, c => c.Contains("Logout"));
        Assert.Contains(result.InventoryRows, r => r.Control.Contains("Logout") && r.Reason == ClickDiscoveryEngine.ReasonDestructive);
        // The three safe routes still discovered.
        Assert.Equal(3, result.DiscoveredRoutes.Count);
    }

    [Fact]
    public async Task DiscoveryOff_ControlsReportedAsNonCrawlable_NoClicks()
    {
        var page = SpaShell();
        var engine = new ClickDiscoveryEngine();

        var result = await engine.RunAsync(page, Host + "/spa/", new ClickDiscoverySettings { Enabled = false }, new ClickDiscoveryDedup());

        Assert.Empty(result.DiscoveredRoutes);
        Assert.Empty(page.ClickedSelectors);
        Assert.False(page.GateEnabled);
        Assert.Equal(0, result.ClicksTriggered);
        Assert.Contains(result.InventoryRows, r => r.Control.Contains("Markets") && r.Reason == ClickDiscoveryEngine.ReasonDisabled);
        Assert.Contains(result.InventoryRows, r => r.Control.Contains("Promotions") && r.Reason == ClickDiscoveryEngine.ReasonDisabled);
        Assert.Contains(result.InventoryRows, r => r.Control.Contains("Results") && r.Reason == ClickDiscoveryEngine.ReasonDisabled);
        // Destructive control still flagged never-triggered even when discovery is off.
        Assert.Contains(result.InventoryRows, r => r.Control.Contains("Logout") && r.Reason == ClickDiscoveryEngine.ReasonDestructive);
    }

    [Fact]
    public async Task PerPageClickBudget_BoundsTriggeredElements()
    {
        var page = SpaShell();
        var engine = new ClickDiscoveryEngine();

        var result = await engine.RunAsync(page, Host + "/spa/", Enabled(budget: 2), new ClickDiscoveryDedup());

        Assert.Equal(2, result.ClicksTriggered);
        Assert.Equal(2, result.DiscoveredRoutes.Count);
        Assert.Contains(result.InventoryRows, r => r.Reason == ClickDiscoveryEngine.ReasonBudget);
    }

    [Fact]
    public async Task Dedup_RepeatedComponent_TriggeredOncePerAudit()
    {
        var page = SpaShell();
        var dedup = new ClickDiscoveryDedup();
        dedup.Add("button||Markets|/spa/markets|"); // already triggered earlier this audit
        var engine = new ClickDiscoveryEngine();

        var result = await engine.RunAsync(page, Host + "/spa/", Enabled(), dedup);

        Assert.DoesNotContain("#nav-markets", page.ClickedSelectors);
        Assert.Contains(result.InventoryRows, r => r.Control.Contains("Markets") && r.Reason == ClickDiscoveryEngine.ReasonDuplicate);
        Assert.Equal(2, result.DiscoveredRoutes.Count); // promos + results
    }

    [Fact]
    public async Task StateChangeWithoutUrlChange_RecordedAsUnaddressableState()
    {
        var page = new ScriptedClickPage { CurrentUrl = Host + "/spa/" };
        page.AddCandidate("button", "load-more", "", "", "Load more", "", "", "#load-more", "button||Load more||");
        page.Outcomes["#load-more"] = new ClickOutcome(NewUrl: null, MutationDelta: 5);
        var engine = new ClickDiscoveryEngine();

        var result = await engine.RunAsync(page, Host + "/spa/", Enabled(), new ClickDiscoveryDedup());

        Assert.Empty(result.DiscoveredRoutes);
        Assert.Contains(result.InventoryRows, r => r.Reason == ClickDiscoveryEngine.ReasonStateChange);
    }

    [Theory]
    [InlineData("Place bet")]
    [InlineData("Deposit")]
    [InlineData("Logout")]
    [InlineData("Buy now")]
    [InlineData("Delete")]
    [InlineData("Pay")]
    [InlineData("Submit")]
    [InlineData("Withdraw")]
    public async Task DestructivePatterns_NeverTriggered(string text)
    {
        var page = new ScriptedClickPage { CurrentUrl = Host + "/live/odds.html" };
        page.AddCandidate("button", "danger", "", "", text, "", "", "#danger", "button||" + text + "||");
        page.Outcomes["#danger"] = new ClickOutcome(NewUrl: Host + "/should-never-happen");
        var engine = new ClickDiscoveryEngine();

        var result = await engine.RunAsync(page, Host + "/live/odds.html", Enabled(), new ClickDiscoveryDedup());

        Assert.Empty(page.ClickedSelectors);
        Assert.Empty(result.DiscoveredRoutes);
        Assert.Single(result.NeverTriggeredDestructive);
        Assert.Contains(result.InventoryRows, r => r.Reason == ClickDiscoveryEngine.ReasonDestructive);
    }

    [Fact]
    public async Task FormSubmissionControl_NeverTriggered()
    {
        var page = new ScriptedClickPage { CurrentUrl = Host + "/pages/postback.aspx" };
        page.AddCandidate("button", "go", "", "submit", "Go", "", "", "#go", "button||Go||");
        page.Outcomes["#go"] = new ClickOutcome(NewUrl: Host + "/submitted");
        var engine = new ClickDiscoveryEngine();

        var result = await engine.RunAsync(page, Host + "/pages/postback.aspx", Enabled(), new ClickDiscoveryDedup());

        Assert.Empty(page.ClickedSelectors);
        Assert.Contains(result.InventoryRows, r => r.Reason == ClickDiscoveryEngine.ReasonFormSubmission);
    }

    [Fact]
    public async Task SafetyFacts_ReportBlockedNonGetAndNeverTriggered()
    {
        var page = SpaShell();
        page.BlockedNonGet = 2;
        var engine = new ClickDiscoveryEngine();

        var result = await engine.RunAsync(page, Host + "/spa/", Enabled(), new ClickDiscoveryDedup());
        var facts = result.ToSafetyFacts(page.BlockedNonGetRequests);

        Assert.Equal(2, facts.BlockedNonGetRequests);
        Assert.Equal(3, facts.ClicksTriggered);
        Assert.Contains(facts.NeverTriggeredDestructive, c => c.Contains("Logout"));
    }

    [Fact]
    public async Task InventoryRows_CarryThePageUrl()
    {
        var page = SpaShell();
        var engine = new ClickDiscoveryEngine();

        var result = await engine.RunAsync(page, Host + "/spa/", Enabled(), new ClickDiscoveryDedup());

        Assert.All(result.InventoryRows, r => Assert.Equal(Host + "/spa/", r.Page));
        Assert.NotEmpty(result.InventoryRows);
    }
}
