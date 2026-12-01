using CrawlForge.Intelligence.MarTech.Consent;
using Xunit;

namespace CrawlForge.Intelligence.Tests.Consent;

/// <summary>
/// WP-11-03 Item B — multi-state selection + sampling (§14.2.1): no carrier → the
/// no-interaction baseline; multi-state samples ≈20 URLs (one per pattern first,
/// configurable cap) or every URL; non-sampled URLs keep the none-state content
/// baseline. The planner selects/samples only — no rendering, no findings.
/// </summary>
public sealed class ConsentStatePlannerTests
{
    private static readonly string[] NoneOnly = ["none"];
    private static readonly string[] AllStates = ["none", "accepted", "rejected"];
    private static readonly string[] RejectedAccepted = ["rejected", "accepted"];

    private static ConsentStateUrlInput Url(int index, string path) =>
        new($"https://fixture.test{path}", path);

    private static ConsentStateDefinitions MultiState(int? sampleSize = null, bool everyUrl = false) =>
        new(AllStates, [], sampleSize, everyUrl);

    [Fact]
    public void NullDefinitions_NoneOnlyBaseline_EveryUrlNone()
    {
        var urls = new[] { Url(0, "/a"), Url(1, "/b"), Url(2, "/c") };
        var plan = ConsentStatePlanner.BuildPlan(null, urls);

        Assert.False(plan.MultiState);
        Assert.Equal(NoneOnly, plan.States);
        Assert.Equal(3, plan.Assignments.Count);
        Assert.All(plan.Assignments, a => Assert.Equal(NoneOnly, a.States));
    }

    [Fact]
    public void NoneOnlyDefinitions_SingleState_EveryUrlNone()
    {
        var definitions = new ConsentStateDefinitions(NoneOnly, [], null, false);
        var plan = ConsentStatePlanner.BuildPlan(definitions, new[] { Url(0, "/a"), Url(1, "/b") });
        Assert.False(plan.MultiState);
        Assert.All(plan.Assignments, a => Assert.Equal(NoneOnly, a.States));
    }

    [Fact]
    public void MultiState_DefaultSample_CapsAt20()
    {
        var urls = Enumerable.Range(0, 50).Select(i => Url(i, $"/page/{i}")).ToArray();
        var plan = ConsentStatePlanner.BuildPlan(MultiState(), urls);

        Assert.True(plan.MultiState);
        Assert.Equal(20, plan.SampleCap);
        Assert.Equal(20, plan.SampledUrlCount);
        Assert.Equal(50, plan.Assignments.Count);
        Assert.Equal(20, plan.Assignments.Count(a => a.States.Count == 3));
        Assert.Equal(30, plan.Assignments.Count(a => a.States.Count == 1));
        // Non-sampled URLs keep the no-interaction content baseline.
        Assert.All(plan.Assignments.Where(a => a.States.Count == 1), a => Assert.Equal("none", a.States[0]));
    }

    [Fact]
    public void MultiState_SamplePrefersOnePerUrlPattern()
    {
        // Three patterns (cat-a/b/c), two URLs each; cap 3 → first of each pattern.
        var urls = new[]
        {
            Url(0, "/cat-a/1"), Url(1, "/cat-a/2"),
            Url(2, "/cat-b/1"), Url(3, "/cat-b/2"),
            Url(4, "/cat-c/1"), Url(5, "/cat-c/2"),
        };
        var plan = ConsentStatePlanner.BuildPlan(MultiState(sampleSize: 3), urls);

        Assert.Equal(3, plan.SampledUrlCount);
        Assert.Equal(3, plan.Assignments[0].States.Count); // /cat-a/1
        Assert.Single(plan.Assignments[1].States);          // /cat-a/2 not sampled
        Assert.Equal(3, plan.Assignments[2].States.Count); // /cat-b/1
        Assert.Equal(3, plan.Assignments[4].States.Count); // /cat-c/1
        Assert.Single(plan.Assignments[3].States);
        Assert.Single(plan.Assignments[5].States);
    }

    [Fact]
    public void MultiState_CustomSampleSize_Honored()
    {
        var urls = Enumerable.Range(0, 30).Select(i => Url(i, $"/p/{i}")).ToArray();
        var plan = ConsentStatePlanner.BuildPlan(MultiState(sampleSize: 5), urls);
        Assert.Equal(5, plan.SampleCap);
        Assert.Equal(5, plan.SampledUrlCount);
    }

    [Fact]
    public void MultiState_SampleEveryUrl_AllUrlsAllStates()
    {
        var urls = Enumerable.Range(0, 50).Select(i => Url(i, $"/page/{i}")).ToArray();
        var plan = ConsentStatePlanner.BuildPlan(MultiState(everyUrl: true), urls);
        Assert.Equal(50, plan.SampledUrlCount);
        Assert.All(plan.Assignments, a => Assert.Equal(3, a.States.Count));
    }

    [Fact]
    public void MultiState_FewerUrlsThanCap_AllSampled()
    {
        var urls = new[] { Url(0, "/a"), Url(1, "/b"), Url(2, "/c") };
        var plan = ConsentStatePlanner.BuildPlan(MultiState(), urls);
        Assert.Equal(3, plan.SampledUrlCount);
        Assert.All(plan.Assignments, a => Assert.Equal(3, a.States.Count));
    }

    [Fact]
    public void States_NoneAlwaysFirst()
    {
        var definitions = new ConsentStateDefinitions(RejectedAccepted, [], null, true);
        var plan = ConsentStatePlanner.BuildPlan(definitions, new[] { Url(0, "/a") });
        Assert.Equal("none", plan.States[0]);
        Assert.Equal("none", plan.Assignments[0].States[0]);
    }

    [Fact]
    public void EveryInputUrl_AppearsExactlyOnce()
    {
        var urls = Enumerable.Range(0, 25).Select(i => Url(i, $"/p/{i}")).ToArray();
        var plan = ConsentStatePlanner.BuildPlan(MultiState(), urls);
        Assert.Equal(urls.Select(u => u.Url), plan.Assignments.Select(a => a.Url));
    }
}
