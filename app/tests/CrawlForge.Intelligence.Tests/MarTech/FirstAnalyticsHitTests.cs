using System.Text.Json;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Contracts.Crawl;
using CrawlForge.Contracts.Enums;
using CrawlForge.Intelligence.MarTech;
using Xunit;

namespace CrawlForge.Intelligence.Tests.MarTech;

/// <summary>
/// WP-12-12 / CR-035 §1 first-observed-analytics-hit tests for
/// <see cref="ConsentModeAnalyzer"/>. The first recognized analytics request
/// over all recognized hits — built-in vendor markers OR user-configured
/// <c>network</c> beacons — is selected by capture timestamp before any
/// gcs/gcd filtering, independently of the first recognized consent-platform
/// load. Assertions target the exact first-hit/platform instants and the
/// gcs/gcd marker selection, never the legacy sequencing verdict literal.
/// </summary>
public sealed class FirstAnalyticsHitTests
{
    // The fixture's first-party measurement beacon: a network /collect hit
    // with no gcs/gcd parameters, recognized only through a local beacon.
    private const string CustomCollectUrl =
        "https://events.target.test/collect?ev=page_view&consent=none";

    // Built-in vendor hit carrying a gcd marker only (no gcs).
    private const string VendorGcdOnlyUrl =
        "https://www.google-analytics.com/g/collect?tid=G-TEST1&gcd=13t3t3";

    // Independent consent-platform load (OneTrust network marker).
    private const string PlatformUrl =
        "https://cdn.cookielaw.org/scripttemplates/otSDKStub.js";

    private static readonly CustomBeaconPattern CustomCollectBeacon =
        new("fixture-collect", @"events\.target\.test/collect", "network");

    private const string ConsentDefaultHtml = """
        <html><head><script>
        gtag('consent', 'default', {ad_storage: 'denied', analytics_storage: 'denied'});
        </script></head><body></body></html>
        """;

    private static DateTimeOffset At(int seconds) => DateTimeOffset.UnixEpoch.AddSeconds(seconds);

    private static ProxyCapturedRequest Custom(int seconds) =>
        AuditContexts.Captured(CustomCollectUrl, seconds);

    private static ProxyCapturedRequest VendorGcd(int seconds) =>
        AuditContexts.Captured(VendorGcdOnlyUrl, seconds);

    private static ProxyCapturedRequest Platform(int seconds) =>
        AuditContexts.Captured(PlatformUrl, seconds);

    private static Task<Contracts.Intelligence.ConsentModeAnalysisResult> Analyze(
        IReadOnlyList<ProxyCapturedRequest> captures,
        MarTechOptions? options = null) =>
        new ConsentModeAnalyzer(new ElementInventoryExtractor(), options).AnalyzeAsync(
            AuditContexts.Create(
                html: ConsentDefaultHtml,
                renderingMode: RenderMode.Always,
                capturedRequests: captures,
                configuration: AuditContexts.Configuration(RenderMode.Always)));

    private static DateTimeOffset? ReadInstant(JsonElement root, string name)
    {
        var property = root.GetProperty(name);
        return property.ValueKind == JsonValueKind.Null ? null : property.GetDateTimeOffset();
    }

    // ── First hit selection (ConsentModeAnalyzer.cs:71–87) ────────────────

    [Fact]
    public async Task FirstHit_CustomNetworkBeaconWithoutGcsGcd_IsSelectedByTimestamp()
    {
        // Earlier recognized custom network /collect (no gcs/gcd), independent
        // platform load in between, later built-in vendor gcd-only hit.
        var result = await Analyze(
            [Custom(2), Platform(4), VendorGcd(6)],
            options: new MarTechOptions { CustomBeacons = [CustomCollectBeacon] });

        using var state = JsonDocument.Parse(result.ConsentStateJson!);

        var firstHit = ReadInstant(state.RootElement, "firstAnalyticsHitAt");
        var platformLoad = ReadInstant(state.RootElement, "consentPlatformLoadAt");
        Assert.NotNull(firstHit);
        Assert.NotNull(platformLoad);
        Assert.Equal(At(2), firstHit!.Value);
        Assert.Equal(At(4), platformLoad!.Value);

        // Marker selection: the unparameterized custom /collect is not a
        // gcs/gcd observation; the later gcd-only vendor hit is.
        var observations = state.RootElement.GetProperty("gcsObservations");
        Assert.Equal(1, observations.GetArrayLength());
        var observation = observations[0];
        Assert.Equal(VendorGcdOnlyUrl, observation.GetProperty("url").GetString());
        Assert.Equal("13t3t3", observation.GetProperty("gcd").GetString());
        Assert.Equal(JsonValueKind.Null, observation.GetProperty("gcs").ValueKind);

        // Platform load is captured independently and exactly once.
        var loads = state.RootElement.GetProperty("consentPlatformLoads");
        Assert.Equal(1, loads.GetArrayLength());
        Assert.Equal("onetrust", loads[0].GetProperty("vendor").GetString());
        Assert.Equal(At(4), loads[0].GetProperty("capturedAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task FirstHit_ReverseInputOrder_UsesTimestampsNotListPosition()
    {
        var result = await Analyze(
            [VendorGcd(6), Platform(4), Custom(2)],
            options: new MarTechOptions { CustomBeacons = [CustomCollectBeacon] });

        using var state = JsonDocument.Parse(result.ConsentStateJson!);

        var firstHit = ReadInstant(state.RootElement, "firstAnalyticsHitAt");
        var platformLoad = ReadInstant(state.RootElement, "consentPlatformLoadAt");
        Assert.NotNull(firstHit);
        Assert.NotNull(platformLoad);
        Assert.Equal(At(2), firstHit!.Value);
        Assert.Equal(At(4), platformLoad!.Value);

        var observations = state.RootElement.GetProperty("gcsObservations");
        Assert.Equal(1, observations.GetArrayLength());
        Assert.Equal(VendorGcdOnlyUrl, observations[0].GetProperty("url").GetString());
    }

    [Fact]
    public async Task FirstHit_BuiltInVendorGcdOnlyEarliest_IsSelected()
    {
        // Built-in marker first in the list and earliest in time: the built-in
        // recognition path also feeds first-hit selection.
        var result = await Analyze(
            [VendorGcd(2), Platform(4), Custom(6)],
            options: new MarTechOptions { CustomBeacons = [CustomCollectBeacon] });

        using var state = JsonDocument.Parse(result.ConsentStateJson!);

        var firstHit = ReadInstant(state.RootElement, "firstAnalyticsHitAt");
        var platformLoad = ReadInstant(state.RootElement, "consentPlatformLoadAt");
        Assert.NotNull(firstHit);
        Assert.NotNull(platformLoad);
        Assert.Equal(At(2), firstHit!.Value);
        Assert.Equal(At(4), platformLoad!.Value);

        var observations = state.RootElement.GetProperty("gcsObservations");
        Assert.Equal(1, observations.GetArrayLength());
        Assert.Equal("13t3t3", observations[0].GetProperty("gcd").GetString());
    }

    // ── Custom-matching negatives (prove the beacon is what recognizes) ────

    [Fact]
    public async Task Unconfigured_CustomCollectUrl_IsNotRecognizedAsAnalyticsHit()
    {
        var result = await Analyze([Custom(2), Platform(4)], options: null);

        using var state = JsonDocument.Parse(result.ConsentStateJson!);

        Assert.Null(ReadInstant(state.RootElement, "firstAnalyticsHitAt"));
        Assert.Equal(0, state.RootElement.GetProperty("gcsObservations").GetArrayLength());

        // The platform load is still recognized independently of the hit lane.
        Assert.Equal(At(4), ReadInstant(state.RootElement, "consentPlatformLoadAt"));
    }

    [Fact]
    public async Task WrongTargetBeacon_DoesNotRecognizeNetworkUrl()
    {
        var result = await Analyze(
            [Custom(2), Platform(4)],
            options: new MarTechOptions
            {
                CustomBeacons =
                [
                    new CustomBeaconPattern(
                        "fixture-collect",
                        @"events\.target\.test/collect",
                        "dom"),
                ],
            });

        using var state = JsonDocument.Parse(result.ConsentStateJson!);

        Assert.Null(ReadInstant(state.RootElement, "firstAnalyticsHitAt"));
        Assert.Equal(0, state.RootElement.GetProperty("gcsObservations").GetArrayLength());
        Assert.Equal(At(4), ReadInstant(state.RootElement, "consentPlatformLoadAt"));
    }
}
