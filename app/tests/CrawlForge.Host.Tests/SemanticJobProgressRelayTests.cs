using System.Collections.Concurrent;
using System.Text.Json;
using CrawlForge.Contracts.Api;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Persistence;
using CrawlForge.Host.Composition;
using CrawlForge.Intelligence.Embeddings;
using Xunit;

namespace CrawlForge.Host.Tests;

/// <summary>
/// WP-12-14 G3: the embedding-completed payload's pass summary is read from the
/// rows the semantic pipeline persisted (metric_summaries + findings), never
/// fabricated. Real persistence ports feed the real relay.
/// </summary>
public sealed class SemanticJobProgressRelayTests
{
    [Fact]
    public async Task FinalReport_ReadsPersistedPassCounts()
    {
        var hub = new CapturingHub();
        var metrics = new FakeReadRepository<MetricSummaryDto>(
            [
                new MetricSummaryDto(1, 7, MetricKeys.SemanticClusters, "{}", 4),
                new MetricSummaryDto(2, 7, MetricKeys.SemanticOpportunities, "{}", 11)
            ],
            (row, query) => Matches(query, "AuditId", row.AuditId) && Matches(query, "MetricKey", row.MetricKey));
        var findings = new FakeReadRepository<FindingDto>(
            [
                new FindingDto(1, 7, FindingRuleKeys.LinkingLowRelevanceLink, default, default, null, "{}", null, false),
                new FindingDto(2, 7, FindingRuleKeys.LinkingLowRelevanceLink, default, default, null, "{}", null, false)
            ],
            (row, query) => Matches(query, "AuditId", row.AuditId) && Matches(query, "RuleKey", row.RuleKey));
        var relay = new SemanticJobProgressRelay(hub, metrics, findings);

        relay.Report(new SemanticJobProgress(7, 120, 130, "onnx", "completed", IsFinal: true));

        var completed = await hub.WaitForEventAsync("embedding-completed");
        using var document = JsonDocument.Parse(completed);
        var passes = document.RootElement.GetProperty("passes");
        Assert.Equal(4, passes.GetProperty("clusters").GetInt32());
        Assert.Equal(11, passes.GetProperty("linkOpportunities").GetInt32());
        Assert.Equal(2, passes.GetProperty("lowRelevanceLinks").GetInt32());
        Assert.Equal("7", document.RootElement.GetProperty("auditId").GetString());
    }

    [Fact]
    public async Task FinalReport_WithoutPersistencePorts_ReportsZeroes_NotFabricatedNumbers()
    {
        var hub = new CapturingHub();
        var relay = new SemanticJobProgressRelay(hub);

        relay.Report(new SemanticJobProgress(7, 120, 130, "onnx", "completed", IsFinal: true));

        var completed = await hub.WaitForEventAsync("embedding-completed");
        using var document = JsonDocument.Parse(completed);
        var passes = document.RootElement.GetProperty("passes");
        Assert.Equal(0, passes.GetProperty("clusters").GetInt32());
        Assert.Equal(0, passes.GetProperty("linkOpportunities").GetInt32());
        Assert.Equal(0, passes.GetProperty("lowRelevanceLinks").GetInt32());
    }

    [Fact]
    public async Task NonFinalReport_EmitsThrottledProgress()
    {
        var hub = new CapturingHub();
        var relay = new SemanticJobProgressRelay(hub);

        relay.Report(new SemanticJobProgress(7, 10, 100, "onnx", "embedding"));

        var progress = await hub.WaitForEventAsync("embedding-progress");
        using var document = JsonDocument.Parse(progress);
        Assert.Equal("7", document.RootElement.GetProperty("auditId").GetString());
        Assert.Equal(10, document.RootElement.GetProperty("embeddedCount").GetInt32());
        Assert.Equal("onnx", document.RootElement.GetProperty("provider").GetString());
    }

    private sealed class CapturingHub : IRealtimeHub
    {
        private readonly ConcurrentQueue<HubEvent> _events = new();
        private readonly TaskCompletionSource _signal = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task PublishAsync(HubEvent hubEvent, CancellationToken cancellationToken = default)
        {
            _events.Enqueue(hubEvent);
            _signal.TrySetResult();
            return Task.CompletedTask;
        }

        public async Task<string> WaitForEventAsync(string name)
        {
            var deadline = TimeSpan.FromSeconds(5);
            var start = Environment.TickCount64;
            while (Environment.TickCount64 - start < deadline.TotalMilliseconds)
            {
                if (_events.TryDequeue(out var hubEvent) && hubEvent.Name == name)
                {
                    return hubEvent.PayloadJson;
                }

                await Task.Delay(10);
            }

            throw new TimeoutException($"No '{name}' event was published.");
        }
    }

    private static bool Matches(ListQuery query, string field, long value) =>
        query.Filters is not null
        && query.Filters.TryGetValue(field, out var raw)
        && raw == value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static bool Matches(ListQuery query, string field, string value) =>
        query.Filters is not null
        && query.Filters.TryGetValue(field, out var raw)
        && raw == value;

    private sealed class FakeReadRepository<TDto>(
        IReadOnlyList<TDto> items,
        Func<TDto, ListQuery, bool> matches) : IReadRepository<TDto> where TDto : class
    {
        public Task<TDto?> GetByIdAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult<TDto?>(null);

        public Task<PagedResult<TDto>> ListAsync(ListQuery query, CancellationToken cancellationToken = default)
        {
            var matching = items.Where(item => matches(item, query)).ToList();
            return Task.FromResult(new PagedResult<TDto>(matching, matching.Count, query.Offset, query.Limit));
        }
    }
}
