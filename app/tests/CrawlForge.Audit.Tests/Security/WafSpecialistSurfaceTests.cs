using CrawlForge.Audit.Security;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Audit.Tests.Security;

/// <summary>
/// Unit tests for the CAP-D2-X01 WAF specialist view binding: provider/class wire
/// values, confidence and facet extraction from the real WP-09-02 evidence
/// payload, ordering and aggregates.
/// </summary>
public sealed class WafSpecialistSurfaceTests
{
    private static WafDetectionDto Detection(
        long urlId,
        WafProvider provider = WafProvider.Cloudflare,
        WafChallengeClass challengeClass = WafChallengeClass.Captcha,
        string? evidenceJson = null,
        bool resolvedByRendering = false) => new(
        Id: 0,
        AuditId: 1,
        UrlId: urlId,
        Provider: provider,
        ChallengeClass: challengeClass,
        EvidenceJson: evidenceJson ?? """{"confidence":0.9,"matchedFacets":["header"]}""",
        SignatureKey: null,
        ResolvedByRendering: resolvedByRendering,
        DetectedAt: DateTimeOffset.Parse("2026-12-13T10:00:00Z"));

    [Fact]
    public void Build_MapsProviderAndChallengeClassToWireValues()
    {
        var summary = WafSpecialistSurface.Build(
        [
            Detection(1, WafProvider.Cloudflare, WafChallengeClass.ManagedChallenge),
            Detection(2, WafProvider.DataDome, WafChallengeClass.RateLimitSoftBlock),
            Detection(3, WafProvider.Other, WafChallengeClass.BotBlock),
        ]);

        Assert.Equal("cloudflare", summary.Detections[0].Provider);
        Assert.Equal("managed-challenge", summary.Detections[0].ChallengeClass);
        Assert.Equal("datadome", summary.Detections[1].Provider);
        Assert.Equal("rate-limit-soft-block", summary.Detections[1].ChallengeClass);
        Assert.Equal("other", summary.Detections[2].Provider);
        Assert.Equal("botblock", summary.Detections[2].ChallengeClass);
    }

    [Fact]
    public void Build_ExtractsConfidenceAndDistinctOrderedFacets()
    {
        const string evidenceJson =
            """{"confidence":0.42,"matchedFacets":["cookie","header","cookie"]}""";
        var detection = Assert.Single(WafSpecialistSurface.Build([Detection(1, evidenceJson: evidenceJson)]).Detections);
        Assert.Equal(0.42, detection.Confidence);
        Assert.Equal(["cookie", "header"], detection.Facets);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[1,2,3]")]
    public void Build_TreatsUnparseableEvidenceAsFullConfidenceWithoutFacets(string? evidenceJson)
    {
        var detection = Assert.Single(WafSpecialistSurface.Build(
        [
            new WafDetectionDto(
                0,
                1,
                1,
                WafProvider.Cloudflare,
                WafChallengeClass.Captcha,
                evidenceJson ?? string.Empty,
                SignatureKey: null,
                ResolvedByRendering: false,
                DetectedAt: DateTimeOffset.Parse("2026-12-13T10:00:00Z")),
        ]).Detections);
        Assert.Equal(1.0, detection.Confidence);
        Assert.Empty(detection.Facets);
    }

    [Fact]
    public void Build_OrdersByConfidenceDescendingThenUrlId()
    {
        var summary = WafSpecialistSurface.Build(
        [
            Detection(5, evidenceJson: """{"confidence":0.2}"""),
            Detection(2, evidenceJson: """{"confidence":0.8}"""),
            Detection(9, evidenceJson: """{"confidence":0.8}"""),
            Detection(1, evidenceJson: """{"confidence":0.5}"""),
        ]);

        Assert.Equal([2, 9, 1, 5], summary.Detections.Select(detection => detection.UrlId));
    }

    [Fact]
    public void Build_AggregatesByProviderAndClass_AndCountsRenderResolutions()
    {
        var summary = WafSpecialistSurface.Build(
        [
            Detection(1, WafProvider.Cloudflare, WafChallengeClass.Captcha),
            Detection(2, WafProvider.Cloudflare, WafChallengeClass.Interstitial, resolvedByRendering: true),
            Detection(3, WafProvider.Akamai, WafChallengeClass.Captcha),
        ]);

        Assert.Equal(3, summary.Total);
        Assert.Equal(2, summary.ByProvider["cloudflare"]);
        Assert.Equal(1, summary.ByProvider["akamai"]);
        Assert.Equal(2, summary.ByChallengeClass["captcha"]);
        Assert.Equal(1, summary.ByChallengeClass["interstitial"]);
        Assert.Equal(1, summary.ResolvedByRendering);
    }

    [Fact]
    public void Build_ResolvesCanonicalUrlsFromTheOptionalMap()
    {
        var summary = WafSpecialistSurface.Build(
            [Detection(7)],
            new Dictionary<long, string> { [7] = "https://target.test/waf" });

        Assert.Equal("https://target.test/waf", Assert.Single(summary.Detections).CanonicalUrl);
        Assert.Null(Assert.Single(WafSpecialistSurface.Build([Detection(7)]).Detections).CanonicalUrl);
    }

    [Fact]
    public void Build_RequiresDetections() => Assert.Throws<ArgumentNullException>(() => WafSpecialistSurface.Build(null!));
}
