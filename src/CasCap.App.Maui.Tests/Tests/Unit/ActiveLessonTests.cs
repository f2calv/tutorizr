using CasCap.Services;
using CasCap.TestData;
using Xunit;

namespace CasCap.Tests.Unit;

/// <summary>Exercises elapsed cues, interruptions and manual restoration without opening a microphone.</summary>
public sealed class ActiveLessonTests
{
    [Fact]
    public async Task PendingMute_RetryPreservesIdentityAndIndependentIntervals()
    {
        var fixture = new CallFixture();
        var controls = new LessonControls(fixture.Clock);
        controls.Observe("connected");
        controls.Observe("muted");
        List<LessonControls.Change> trace = [];
        await controls.DrainAsync(change =>
        {
            trace.Add(change);
            return Task.FromResult(change.Kind != "muted");
        });
        Assert.True(controls.PendingMute);
        fixture.Clock.Advance(TimeSpan.FromSeconds(7));
        controls.Observe("disconnected");
        fixture.Clock.Advance(TimeSpan.FromSeconds(3));
        controls.Observe("reconnected");
        fixture.Clock.Advance(TimeSpan.FromSeconds(10));
        controls.Observe("unmuted");
        await controls.DrainAsync(change =>
        {
            trace.Add(change);
            return Task.FromResult(true);
        });
        Assert.Same(trace[1], trace[2]);
        Assert.Equal([1, 2, 2, 3, 4, 5], trace.Select(change => change.Sequence));
        Assert.Equal(3000, trace[4].ElapsedMs);
        Assert.Equal(20000, trace[5].ElapsedMs);
    }

    [Fact]
    public void ActiveLesson_ElevenMinutesProducesExactlyTwoCues()
    {
        var fixture = new CallFixture();
        var clock = new LessonClock(fixture.Clock);
        var generation = clock.Begin();
        clock.Apply(generation, 1, "connected");
        var ticks = 0;
        clock.Schedule(id =>
        {
            ticks++;
            if (clock.TakePeriodic(id))
                fixture.RecordAudio("elapsed");
        });
        for (var i = 0; i < 660; i++)
            fixture.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal([TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(10)], fixture.Audio.Select(a => a.At));
        Assert.True(clock.Connected);
        clock.Stop();
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(660, ticks);
        Assert.False(clock.TakePeriodic(generation));
    }

    [Fact]
    public void RouteLoss_RestorationDoesNotUnmuteOrReplayMissedCue()
    {
        var fixture = new CallFixture();
        var clock = new LessonClock(fixture.Clock);
        var generation = clock.Begin();
        clock.Apply(generation, 1, "connected");
        clock.LoseRoute();
        Assert.False(clock.AudioAvailable);
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));
        Assert.False(clock.TakePeriodic(generation));
        clock.RestoreRoute();
        clock.SetMuted(true, confirmed: false);
        clock.Apply(generation, 2, "reconnecting");
        clock.Apply(generation, 3, "connected");
        clock.SetMuted(true, confirmed: true);
        Assert.True(clock.Muted);
        Assert.False(clock.TakePeriodic(generation));
        fixture.Clock.Advance(TimeSpan.FromMinutes(5));
        Assert.False(clock.TakePeriodic(generation, countdownDue: true));
        Assert.False(clock.TakePeriodic(generation));
    }
}
