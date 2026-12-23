using System.Collections.Concurrent;
using System.Text.Json;
using CrawlForge.Api.Hubs;
using CrawlForge.Contracts.Api;
using CrawlForge.Data.Sqlite;
using Xunit;

namespace CrawlForge.Host.Tests;

/// <summary>
/// WP-12-14 system-health conformance (FS-CRAWL-002 §7.2/§7.3, criterion
/// #41): the sampler fills every locked field (nullable WAL), the REST
/// snapshot mirrors the heartbeat payload, and the hub emits the heartbeat
/// every 2 seconds only while a shell client is connected, with the frozen
/// camelCase wire shape.
/// </summary>
public sealed class SystemHealthConformanceTests
{
    [Fact]
    public void Sampler_CapturesEveryLockedField()
    {
        var sampler = new SystemHealthSampler(new FixedWalSource(4096), () => 42);
        var payload = sampler.CapturePayload();

        Assert.True(payload.BackendWorkingSetBytes > 0);
        Assert.True(payload.ManagedHeapBytes >= 0);
        Assert.True(payload.GcGen0Count >= 0);
        Assert.True(payload.GcGen1Count >= 0);
        Assert.True(payload.GcGen2Count >= 0);
        Assert.Equal(4096, payload.SqliteWalBytes);
        Assert.Equal(42, payload.AuditId);
        Assert.NotEqual(default, payload.Timestamp);

        // REST snapshot is the same measurement surface in the locked shape.
        // Working set / heap are live process counters and move between two
        // captures, so only their presence and the stable fields are asserted.
        var snapshot = sampler.CaptureSnapshot();
        Assert.True(snapshot.WorkingSetBytes > 0);
        Assert.True(snapshot.GcHeapBytes >= 0);
        Assert.Equal(payload.SqliteWalBytes, snapshot.WalSizeBytes);
        Assert.NotEqual(default, snapshot.Timestamp);
        Assert.True(sampler.GetSnapshot().WorkingSetBytes > 0);
    }

    [Fact]
    public void Sampler_NullWal_ForExternalProvider()
    {
        var sampler = new SystemHealthSampler();
        Assert.Null(sampler.CapturePayload().SqliteWalBytes);
    }

    [Fact]
    public void Sampler_UsesTheInjectedClock()
    {
        var fixedTime = new DateTimeOffset(2026, 5, 1, 12, 30, 0, TimeSpan.Zero);
        var sampler = new SystemHealthSampler(timeProvider: new FixedTimeProvider(fixedTime));
        Assert.Equal(fixedTime, sampler.CapturePayload().Timestamp);
    }

    [Fact]
    public async Task Heartbeat_EveryTwoSeconds_OnlyWhileConnected()
    {
        var time = new ManualTimeProvider();
        var channel = new RecordingChannel();
        var sampler = new MutableSampler();
        await using var service = new RealtimeHubService(channel, sampler, time);

        // No shell client: no heartbeat even after many intervals.
        time.Advance(TimeSpan.FromSeconds(10));
        Assert.DoesNotContain(channel.Events, record => record.Name == HubEventCatalog.SystemHealth);

        await service.ConnectAsync("conn-1");
        time.Advance(TimeSpan.FromSeconds(2));
        var first = Assert.Single(channel.Events, record => record.Name == HubEventCatalog.SystemHealth);
        Assert.Null(first.Group); // independent of per-audit subscriptions

        using (var document = JsonDocument.Parse(first.PayloadJson))
        {
            var root = document.RootElement;
            Assert.True(root.TryGetProperty("timestamp", out _));
            Assert.Equal(1_000_000, root.GetProperty("backendWorkingSetBytes").GetInt64());
            Assert.Equal(500_000, root.GetProperty("managedHeapBytes").GetInt64());
            Assert.Equal(3, root.GetProperty("gcGen0Count").GetInt32());
            Assert.Equal(2, root.GetProperty("gcGen1Count").GetInt32());
            Assert.Equal(1, root.GetProperty("gcGen2Count").GetInt32());
            Assert.Equal(4096, root.GetProperty("sqliteWalBytes").GetInt64());
            Assert.True(root.TryGetProperty("auditId", out var auditId));
            Assert.Equal(JsonValueKind.Null, auditId.ValueKind);
        }

        time.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(2, channel.Events.Count(record => record.Name == HubEventCatalog.SystemHealth));

        await service.DisconnectAsync("conn-1");
        time.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(2, channel.Events.Count(record => record.Name == HubEventCatalog.SystemHealth));
    }

    [Fact]
    public async Task Heartbeat_IncludesRunningAuditId_AndNullWal()
    {
        var time = new ManualTimeProvider();
        var channel = new RecordingChannel();
        var sampler = new MutableSampler
        {
            Payload = new SystemHealthPayload(DateTimeOffset.UnixEpoch, 1, 2, 0, 0, 0, null, 77)
        };
        await using var service = new RealtimeHubService(channel, sampler, time);
        await service.ConnectAsync("conn-1");
        time.Advance(TimeSpan.FromSeconds(2));

        var beat = Assert.Single(channel.Events, record => record.Name == HubEventCatalog.SystemHealth);
        Assert.Contains("\"auditId\":\"77\"", beat.PayloadJson, StringComparison.Ordinal);
        Assert.Contains("\"sqliteWalBytes\":null", beat.PayloadJson, StringComparison.Ordinal);
    }

    private sealed record SentRecord(string Name, string PayloadJson, string? Group);

    private sealed class RecordingChannel : IHubClientChannel
    {
        public ConcurrentQueue<SentRecord> Events { get; } = new();

        public Task SendAllAsync(string eventName, string payloadJson, CancellationToken cancellationToken = default)
        {
            Events.Enqueue(new SentRecord(eventName, payloadJson, null));
            return Task.CompletedTask;
        }

        public Task SendGroupAsync(string groupName, string eventName, string payloadJson, CancellationToken cancellationToken = default)
        {
            Events.Enqueue(new SentRecord(eventName, payloadJson, groupName));
            return Task.CompletedTask;
        }

        public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FixedWalSource : IWalSizeSource
    {
        private readonly long? _size;
        public FixedWalSource(long? size) => _size = size;
        public long? TryGetWalSizeBytes() => _size;
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;
        public FixedTimeProvider(DateTimeOffset now) => _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
    }

    private sealed class MutableSampler : ISystemHealthSampler
    {
        public SystemHealthPayload Payload { get; set; } =
            new(DateTimeOffset.UnixEpoch, 1_000_000, 500_000, 3, 2, 1, 4096, null);

        public SystemHealthSnapshot CaptureSnapshot() =>
            new(Payload.BackendWorkingSetBytes, Payload.ManagedHeapBytes, Payload.SqliteWalBytes, Payload.Timestamp);

        public SystemHealthPayload CapturePayload() => Payload;
    }

    /// <summary>Deterministic clock driving the hub's flush and heartbeat timers.</summary>
    private sealed class ManualTimeProvider : TimeProvider
    {
        private readonly List<ManualTimer> _timers = [];
        private DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new ManualTimer(this, callback, state, _now + dueTime, period);
            _timers.Add(timer);
            return timer;
        }

        public void Advance(TimeSpan delta)
        {
            var target = _now + delta;
            while (true)
            {
                ManualTimer? next = null;
                foreach (var timer in _timers)
                {
                    if (timer.DueAt is { } due
                        && due <= target
                        && (next?.DueAt is not { } nextDue || due < nextDue))
                    {
                        next = timer;
                    }
                }

                if (next is null)
                {
                    break;
                }

                _now = next.DueAt!.Value;
                next.Fire();
            }

            _now = target;
        }

        private sealed class ManualTimer : ITimer
        {
            private readonly ManualTimeProvider _owner;
            private readonly TimerCallback _callback;
            private readonly object? _state;
            private TimeSpan _period;
            private bool _disposed;

            public ManualTimer(
                ManualTimeProvider owner,
                TimerCallback callback,
                object? state,
                DateTimeOffset dueAt,
                TimeSpan period)
            {
                _owner = owner;
                _callback = callback;
                _state = state;
                DueAt = dueAt;
                _period = period;
            }

            public DateTimeOffset? DueAt { get; private set; }

            public void Fire()
            {
                if (_disposed)
                {
                    return;
                }

                DueAt = _period > TimeSpan.Zero ? DueAt!.Value + _period : null;
                _callback(_state);
            }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                _period = period;
                DueAt = _owner._now + dueTime;
                return true;
            }

            public void Dispose() => _disposed = true;

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }
}
