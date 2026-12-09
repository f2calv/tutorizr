using CasCap.AgentRuntime.Client;
using CasCap.AgentRuntime.Contracts.V1;
using CasCap.AgentRuntime.Contracts.V1.Constants;
using Microsoft.Identity.Client;
using System.Net;
using System.Text.Json;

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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task End_AuthenticationFailureRecoveryHangsUpAndReleasesObservation(bool failFinalRead)
    {
        // Regression: a faulted optional auth observer used to prevent the runtime hang-up after auth recovered.
        var log = new ToolActivityLog();
        var monitor = new ToolActivityMonitor(log, TimeProvider.System);
        using var handler = new ActivityHandler();
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://runtime.example.com/") };
        var client = new AgentRuntimeClient(httpClient);
        Task<RealtimeToolActivityResponse?> Read(CancellationToken token) =>
            client.GetRealtimeToolActivityAsync("example", "example-call", token);
        monitor.Start(Read);
        var cancellation = ObserverCancellation(monitor);
        AssertAuthenticationStatus(log);
        handler.AuthenticationFails = false;

        var summary = await monitor.EndAsync(async () =>
        {
            var result = await client.EndRealtimeCallAsync("example", "example-call", TestContext.Current.CancellationToken);
            handler.AuthenticationFails = failFinalRead;
            await monitor.ReadAsync(Read, TestContext.Current.CancellationToken);
            return result;
        });

        Assert.NotNull(summary);
        Assert.Equal(RealtimeCallEndReason.ClientRequested, summary.EndReason);
        Assert.Equal(1, handler.HangUps);
        Assert.Equal(2, handler.Reads);
        AssertObserverReleased(monitor, cancellation);
        if (failFinalRead)
            AssertAuthenticationStatus(log);
        else
            Assert.Contains("Final runtime activity", log.Status, StringComparison.Ordinal);

        monitor.Start(_ => Task.FromResult<RealtimeToolActivityResponse?>(Response() with { Completed = true }));
        await monitor.EndAsync(() => Task.FromResult<RealtimeCallSummaryResponse?>(null));
        Assert.Equal(1, handler.HangUps);
    }

    [Fact]
    public async Task End_UnexpectedObserverFailureStillAttemptsHangUpAndDoesNotRetainFault()
    {
        var monitor = new ToolActivityMonitor(new ToolActivityLog(), TimeProvider.System);
        var failure = new InvalidOperationException("Unexpected observer failure.");
        monitor.Start(_ => throw failure);
        var cancellation = ObserverCancellation(monitor);
        var attempts = 0;
        Task<RealtimeCallSummaryResponse?> HangUp()
        {
            attempts++;
            return Task.FromResult<RealtimeCallSummaryResponse?>(null);
        }

        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => monitor.EndAsync(HangUp)));
        Assert.Equal(1, attempts);
        AssertObserverReleased(monitor, cancellation);
        monitor.Start(_ => Task.FromResult<RealtimeToolActivityResponse?>(Response() with { Completed = true }));
        await monitor.EndAsync(() => Task.FromResult<RealtimeCallSummaryResponse?>(null));
        Assert.Equal(1, attempts);
    }

    [Fact]
    public async Task End_CancelsPendingObservationAndDoesNotReplayUncertainHangUp()
    {
        var monitor = new ToolActivityMonitor(new ToolActivityLog(), TimeProvider.System);
        var stopped = false;
        monitor.Start(async token =>
        {
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return null;
            }
            finally
            {
                stopped = true;
            }
        });
        var cancellation = ObserverCancellation(monitor);
        var attempts = 0;
        await Assert.ThrowsAsync<HttpRequestException>(() => monitor.EndAsync(() =>
        {
            Assert.True(stopped);
            attempts++;
            throw new HttpRequestException("Uncertain hang-up outcome.");
        }));
        Assert.Equal(1, attempts);
        AssertObserverReleased(monitor, cancellation);
    }

    [Fact]
    public async Task Read_PropagatesCallerCancellation()
    {
        var log = new ToolActivityLog();
        var monitor = new ToolActivityMonitor(log, TimeProvider.System);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => monitor.ReadAsync(
            token => Task.FromCanceled<RealtimeToolActivityResponse?>(token), cancellation.Token));
        Assert.DoesNotContain("failed", log.Status, StringComparison.Ordinal);
    }

    [Fact]
    public void Apply_ReportsAnIncompleteFinalSnapshot()
    {
        var log = new ToolActivityLog();
        log.Apply(Response(1) with { Completed = true, Incomplete = true });
        Assert.Contains("may be incomplete", log.Status, StringComparison.Ordinal);
    }

    private static CancellationTokenSource ObserverCancellation(ToolActivityMonitor monitor) =>
        Assert.IsType<CancellationTokenSource>(typeof(ToolActivityMonitor)
            .GetField("_cancellation", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(monitor));

    private static void AssertObserverReleased(ToolActivityMonitor monitor, CancellationTokenSource cancellation)
    {
        Assert.True(cancellation.IsCancellationRequested);
        Assert.Throws<ObjectDisposedException>(() => _ = cancellation.Token);
        Assert.Null(typeof(ToolActivityMonitor).GetField("_cancellation", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(monitor));
        Assert.Same(Task.CompletedTask, typeof(ToolActivityMonitor)
            .GetField("_observation", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(monitor));
    }

    private static void AssertAuthenticationStatus(ToolActivityLog log)
    {
        Assert.False(log.HasEntries);
        Assert.Equal("Tool activity authentication failed. Voice is unaffected; activity may be incomplete.", log.Status);
    }

    private sealed class ActivityHandler : HttpMessageHandler
    {
        public bool AuthenticationFails { get; set; } = true;

        public int Reads { get; private set; }

        public int HangUps { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Get)
            {
                Reads++;
                if (AuthenticationFails)
                    throw new MsalClientException("authentication_failed", "private authentication details");
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(JsonSerializer.Serialize(Response() with { Completed = true })),
                });
            }
            Assert.Equal(HttpMethod.Delete, request.Method);
            Assert.Equal("/api/v1/agents/example/realtime/calls/example-call", request.RequestUri!.AbsolutePath);
            HangUps++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"endReason":"ClientRequested","durationSeconds":1,"usage":{}}"""),
            });
        }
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
