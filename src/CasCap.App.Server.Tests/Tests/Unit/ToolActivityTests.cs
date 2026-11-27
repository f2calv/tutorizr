using CasCap.AgentRuntime.Contracts.V1;
using CasCap.AgentRuntime.Contracts.V1.Constants;

namespace CasCap.Tests.Unit;

/// <summary>Verifies bounded transient tool display, replica deduplication and visible monitoring failures.</summary>
[Trait("Category", "Diagnostics")]
public sealed class ToolActivityTests
{
    [Fact]
    public void Apply_DeduplicatesOutOfOrderSnapshotsAndClearDoesNotReplayOldEvents()
    {
        var log = new ToolActivityLog();
        Assert.False(log.Enabled);
        log.Begin();
        log.Apply(Response(1, 2));
        log.Apply(Response(1));
        log.Apply(Response(1, 2, 3));

        Assert.Equal(3, log.GetText().Split(Environment.NewLine).Length);
        Assert.Contains("00:12 | #1 record_mistake | succeeded | 84 ms", log.GetText(), StringComparison.Ordinal);
        log.Clear();
        log.Apply(Response(1, 2, 3));
        Assert.False(log.HasEntries);
        log.Apply(Response(3, 4));
        Assert.Single(log.GetText().Split(Environment.NewLine));
        log.Begin();
        log.Apply(Response(1));
        Assert.Contains("#1", log.GetText(), StringComparison.Ordinal);
    }

    [Fact]
    public void Apply_BoundsLocalHistoryAndShowsTruncationAndCompletion()
    {
        var log = new ToolActivityLog();
        log.Begin();
        log.Apply(Response([.. Enumerable.Range(1, 100).Select(value => (long)value)]));
        log.Apply(Response(101) with { DroppedEvents = 1, Completed = true });

        Assert.Equal(100, log.GetText().Split(Environment.NewLine).Length);
        Assert.DoesNotContain("| #1 ", log.GetText(), StringComparison.Ordinal);
        Assert.Contains("Final runtime activity", log.Status, StringComparison.Ordinal);
        Assert.Contains("Older events may be omitted", log.Status, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Monitor_ReportsUnavailableAndHttpFailuresWithoutRemoteDetails(bool throws)
    {
        var log = new ToolActivityLog();
        var monitor = new ToolActivityMonitor(log, TimeProvider.System);
        Task<RealtimeToolActivityResponse?> Read(CancellationToken token) => throws
            ? throw new HttpRequestException("private response body")
            : Task.FromResult<RealtimeToolActivityResponse?>(null);

        await monitor.FollowAsync(Read, TestContext.Current.CancellationToken);

        Assert.False(log.HasEntries);
        Assert.DoesNotContain("private", log.Status, StringComparison.Ordinal);
        Assert.Contains(throws ? "Could not read" : "unavailable", log.Status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Monitor_StopsOnCompletedSnapshotAndHonoursCancellation()
    {
        var log = new ToolActivityLog();
        var monitor = new ToolActivityMonitor(log, TimeProvider.System);
        await monitor.FollowAsync(_ => Task.FromResult<RealtimeToolActivityResponse?>(Response(1) with { Completed = true }),
            TestContext.Current.CancellationToken);
        Assert.True(log.HasEntries);
        Assert.Contains("Final", log.Status, StringComparison.Ordinal);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        await monitor.FollowAsync(_ => throw new InvalidOperationException("Must not issue a request."), cancellation.Token);
    }

    [Fact]
    public void Apply_ReportsAnIncompleteFinalSnapshot()
    {
        var log = new ToolActivityLog();
        log.Apply(Response(1) with { Completed = true, Incomplete = true });
        Assert.Contains("may be incomplete", log.Status, StringComparison.Ordinal);
    }

    private static RealtimeToolActivityResponse Response(params long[] sequences) => new()
    {
        Entries = sequences.Select(sequence => new RealtimeToolActivityEntry
        {
            Sequence = sequence,
            Invocation = sequence,
            ToolName = "record_mistake",
            Status = RealtimeToolActivityStatus.Succeeded,
            OffsetMilliseconds = 12000,
            DurationMilliseconds = 84,
        }).ToArray(),
        DroppedEvents = 0,
        Completed = false,
    };
}
