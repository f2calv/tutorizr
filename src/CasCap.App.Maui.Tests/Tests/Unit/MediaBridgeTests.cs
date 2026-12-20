using CasCap.Services;
using CasCap.TestData;
using Xunit;

namespace CasCap.Tests.Unit;

/// <summary>Replays bridge transitions against the same clock used by the call service.</summary>
public sealed class MediaBridgeTests
{
    [Fact]
    public void Outage_DiscardsMissedCuesAndDoesNotReopenUnconfirmedInput()
    {
        var clock = new LessonClock(new CallFixture().Clock);
        var generation = clock.Begin();
        Assert.True(clock.Apply(generation, 1, "connected"));
        clock.SetMuted(true, confirmed: true);
        Assert.True(clock.Apply(generation, 2, "reconnecting"));
        Assert.False(clock.AdvanceCue(generation, false, 1));
        Assert.True(clock.Apply(generation, 3, "connected"));
        Assert.False(clock.AdvanceCue(generation, false, 1));
        Assert.True(clock.AdvanceCue(generation, true, 1));
        clock.SetMuted(false, confirmed: false);
        Assert.True(clock.Muted);
        Assert.False(clock.MuteConfirmed);
        Assert.True(clock.Apply(generation, 4, "sound"));
        Assert.False(clock.ExternalSound);
    }

    [Fact]
    public void Connection_ExcludesSetupButKeepsDeadlineAndElapsedAcrossReconnect()
    {
        var time = new CallFixture().Clock;
        var clock = new LessonClock(time);
        var generation = clock.Begin();
        var sent = time.GetTimestamp();
        time.Advance(TimeSpan.FromSeconds(3));
        clock.Anchor(generation, sent, TimeSpan.FromSeconds(60));
        Assert.Equal(TimeSpan.FromSeconds(57), clock.Remaining);
        Assert.True(clock.Apply(generation, 1, "connected"));
        time.Advance(TimeSpan.FromSeconds(10));
        Assert.True(clock.Apply(generation, 2, "reconnecting"));
        time.Advance(TimeSpan.FromSeconds(2));
        Assert.True(clock.Apply(generation, 3, "connected"));
        clock.Anchor(generation, time.GetTimestamp(), TimeSpan.FromMinutes(2));
        Assert.Equal(TimeSpan.FromSeconds(12), clock.Elapsed);
        Assert.Equal(TimeSpan.FromSeconds(45), clock.Remaining);
        clock.Stop();
        time.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(TimeSpan.FromSeconds(12), clock.Elapsed);
        Assert.False(clock.Apply(generation, 4, "connected"));
        var next = clock.Begin();
        Assert.False(clock.Apply(generation, 5, "speaking"));
        Assert.True(clock.Apply(next, 1, "connected"));
        Assert.Null(clock.Remaining);
        Assert.Equal(TimeSpan.Zero, clock.Elapsed);
    }

    [Fact]
    public void Playback_LateStopCannotInterruptNewerPlayback()
    {
        var clock = new LessonClock(new CallFixture().Clock);
        var generation = clock.Begin();
        Assert.True(clock.Apply(generation, 1, "connected"));
        Assert.True(clock.Apply(generation, 2, "speaking"));
        Assert.True(clock.Apply(generation, 4, "speaking"));
        Assert.False(clock.Apply(generation, 3, "listening"));
        Assert.True(clock.Apply(generation, 5, "input-start"));
        Assert.True(clock.OutputPlaying);
        Assert.True(clock.InputSpeaking);
        Assert.True(clock.Apply(generation, 6, "listening"));
        Assert.False(clock.Apply(generation, 6, "listening"));
        Assert.False(clock.OutputPlaying);
    }
}
