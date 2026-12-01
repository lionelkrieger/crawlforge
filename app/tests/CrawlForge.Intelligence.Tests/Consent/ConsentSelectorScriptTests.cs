using CrawlForge.Intelligence.MarTech.Consent;
using Xunit;

namespace CrawlForge.Intelligence.Tests.Consent;

/// <summary>
/// WP-11-03 Item B — the consent-application script builder (the WP-11-02 CDP
/// hand-off). No-interaction is a no-op; accepted/rejected click the resolved
/// selector; selectors are JSON-escaped; banner detection matches any selector.
/// </summary>
public sealed class ConsentSelectorScriptTests
{
    private static readonly string[] TwoSelectors = ["#a", "#b"];
    private static readonly string[] BlankAndSelector = ["", "  ", "#a"];

    [Fact]
    public void None_IsNoInteractionNoOp()
    {
        var script = ConsentSelectorScript.BuildApplyScript("none", "#accept", "#reject");
        Assert.Contains("no-interaction", script);
        Assert.DoesNotContain(".click()", script);
    }

    [Fact]
    public void Accepted_ClicksTheAcceptSelector()
    {
        var script = ConsentSelectorScript.BuildApplyScript("accepted", "#accept", "#reject");
        Assert.Contains("#accept", script);
        Assert.DoesNotContain("#reject", script);
        Assert.Contains(".click()", script);
        Assert.Contains("not-found", script);
    }

    [Fact]
    public void Rejected_ClicksTheRejectSelector()
    {
        var script = ConsentSelectorScript.BuildApplyScript("rejected", "#accept", "#reject");
        Assert.Contains("#reject", script);
        Assert.DoesNotContain("#accept", script);
        Assert.Contains(".click()", script);
    }

    [Fact]
    public void Accepted_WithoutSelector_ReportsNoSelector()
    {
        var script = ConsentSelectorScript.BuildApplyScript("accepted", null, "#reject");
        Assert.Contains("no-selector", script);
        Assert.DoesNotContain(".click()", script);
    }

    [Fact]
    public void UnknownState_ReportsNoSelector()
    {
        var script = ConsentSelectorScript.BuildApplyScript("dismissed", "#accept", "#reject");
        Assert.Contains("no-selector", script);
    }

    [Fact]
    public void SelectorWithQuotes_IsJsonEscaped()
    {
        var script = ConsentSelectorScript.BuildApplyScript("accepted", "[data-x=\"y\"]", null);
        // System.Text.Json's default encoder escapes the selector's double quotes as
        // \u0022 (the injection-safe JSON form), so no raw quote can break out of the
        // JS string literal.
        Assert.Contains("\\u0022", script);
        Assert.DoesNotContain("data-x=\"y\"", script);
        Assert.Contains(".click()", script);
    }

    [Fact]
    public void BannerDetection_EmptySelectors_IsFalse() =>
        Assert.Equal("false", ConsentSelectorScript.BuildBannerDetectionScript([]));

    [Fact]
    public void BannerDetection_MatchesAnySelector()
    {
        var script = ConsentSelectorScript.BuildBannerDetectionScript(TwoSelectors);
        Assert.Contains("#a", script);
        Assert.Contains("#b", script);
        Assert.Contains(".some(", script);
    }

    [Fact]
    public void BannerDetection_SkipsBlankSelectors()
    {
        var script = ConsentSelectorScript.BuildBannerDetectionScript(BlankAndSelector);
        Assert.Contains("#a", script);
        Assert.Contains(".some(", script);
    }
}
