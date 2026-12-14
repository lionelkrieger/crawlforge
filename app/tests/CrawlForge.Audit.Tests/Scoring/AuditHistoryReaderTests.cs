using System.Text.Json;
using CrawlForge.Audit.Scoring;
using CrawlForge.Audit.Tests.Scoring.Support;
using CrawlForge.Contracts.Entities;
using CrawlForge.Data.Repositories;
using Xunit;

namespace CrawlForge.Audit.Tests.Scoring;

/// <summary>
/// Audit-history and score-trend suite (FS-CRAWL-001 §8.1/§8.2/§9.5): stored
/// audit rows ordered by start time, the persisted score snapshot per audit,
/// the consumer counter keys, soft-delete exclusion, and the chronological
/// score trend. Real stack: migrated SQLite.
/// </summary>
public class AuditHistoryReaderTests
{
    [Fact]
    public async Task ReadProjectHistory_OrdersByStart_AndBuildsScoreTrend()
    {
        var stack = await ScoringRealStack.CreateAsync();
        await using var _ = stack;
        var older = await stack.AddAuditAtAsync(new DateTimeOffset(2026, 2, 1, 9, 0, 0, TimeSpan.Zero));
        var newer = await stack.AddAuditAtAsync(new DateTimeOffset(2026, 3, 1, 9, 0, 0, TimeSpan.Zero));

        var scoring = new AuditScoringService(stack.Provider);
        var recorder = new AuditScoreRecorder(stack.Provider);
        await stack.AddFindingAsync(older, "r.e", Contracts.Enums.AuditCategory.Content, Contracts.Enums.FindingSeverity.Error);
        await stack.AddFindingAsync(newer, "r.e", Contracts.Enums.AuditCategory.Content, Contracts.Enums.FindingSeverity.Error);
        await recorder.RecordAsync(older, await scoring.ComputeAsync(older));
        await recorder.RecordAsync(newer, await scoring.ComputeAsync(newer));

        var result = await new AuditHistoryReader(stack.Provider).ReadProjectHistoryAsync(stack.ProjectId);

        Assert.Equal(stack.ProjectId, result.ProjectId);
        var entries = result.Entries;
        Assert.True(entries.Count >= 3); // seeded audit + two added
        Assert.Equal(entries.Select(e => e.StartedAt), entries.OrderBy(e => e.StartedAt).Select(e => e.StartedAt));
        var trend = result.ScoreTrend;
        Assert.Equal(2, trend.Count);
        Assert.Equal(older, trend[0].AuditId);
        Assert.Equal(newer, trend[1].AuditId);
        Assert.True(trend[0].StartedAt < trend[1].StartedAt);
        Assert.True(trend[0].OverallScore > 0);
        Assert.Contains(trend[0].Categories, c => c.Category == Contracts.Enums.AuditCategory.Content);
    }

    [Fact]
    public async Task ReadProjectHistory_ParsesConsumerCounterKeys()
    {
        var stack = await ScoringRealStack.CreateAsync();
        await using var _ = stack;
        var counters = JsonSerializer.Serialize(new
        {
            discovered = 12L,
            fetched = 10L,
            failed = 2L,
            blocked = 1L,
            wafBlocked = 1L
        });
        var audit = await stack.AddAuditAtAsync(new DateTimeOffset(2026, 2, 1, 9, 0, 0, TimeSpan.Zero), countersJson: counters);

        var result = await new AuditHistoryReader(stack.Provider).ReadProjectHistoryAsync(stack.ProjectId);

        var entry = Assert.Single(result.Entries, e => e.AuditId == audit);
        Assert.Equal(12L, entry.Counters.Queued);
        Assert.Equal(10L, entry.Counters.Fetched);
        Assert.Equal(2L, entry.Counters.Error);
        Assert.Equal(1L, entry.Counters.Blocked);
        Assert.Equal(1L, entry.Counters.WafBlocked);
    }

    [Fact]
    public async Task ReadProjectHistory_ExcludesSoftDeletedAudits()
    {
        var stack = await ScoringRealStack.CreateAsync();
        await using var _ = stack;
        var audit = await stack.AddAuditAtAsync(new DateTimeOffset(2026, 2, 1, 9, 0, 0, TimeSpan.Zero));
        var repository = new SqlRepository<AuditDto>(stack.Provider);
        var row = await repository.GetByIdAsync(audit);
        await repository.UpdateAsync(row! with { IsDeleted = true });

        var result = await new AuditHistoryReader(stack.Provider).ReadProjectHistoryAsync(stack.ProjectId);

        Assert.DoesNotContain(result.Entries, e => e.AuditId == audit);
    }

    [Fact]
    public async Task ReadProjectHistory_MalformedCounters_DegradeToZero()
    {
        var stack = await ScoringRealStack.CreateAsync();
        await using var _ = stack;
        var audit = await stack.AddAuditAtAsync(new DateTimeOffset(2026, 2, 1, 9, 0, 0, TimeSpan.Zero), countersJson: "not-json");

        var result = await new AuditHistoryReader(stack.Provider).ReadProjectHistoryAsync(stack.ProjectId);

        var entry = Assert.Single(result.Entries, e => e.AuditId == audit);
        Assert.Equal(0, entry.Counters.Queued);
        Assert.Equal(0, entry.Counters.Fetched);
        Assert.Null(entry.Counters.WafBlocked);
        Assert.Null(entry.OverallScore);
        Assert.Empty(entry.Categories);
    }

    [Fact]
    public async Task ReadProjectHistory_EmptyProject_ReturnsNoEntriesOrTrend()
    {
        var stack = await ScoringRealStack.CreateAsync();
        await using var _ = stack;

        var result = await new AuditHistoryReader(stack.Provider).ReadProjectHistoryAsync(999_999L);

        Assert.Empty(result.Entries);
        Assert.Empty(result.ScoreTrend);
    }
}
