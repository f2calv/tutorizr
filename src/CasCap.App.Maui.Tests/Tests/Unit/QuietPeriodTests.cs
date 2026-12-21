using CasCap.Services;
using CasCap.TestData;
using Xunit;

namespace CasCap.Tests.Unit;

/// <summary>Checks uninterrupted quiet against the production monotonic call clock.</summary>
public sealed class QuietPeriodTests
{
    [Fact]
    public void Quiet_PromptsOnceAndEndsAtNinetyDespiteNoticePlayback()
    {
        var fixture = new CallFixture();
        var clock = new LessonClock(fixture.Clock);
        var id = clock.Begin();
        clock.Apply(id, 1, "connected");
        fixture.Clock.Advance(TimeSpan.FromSeconds(59));
        Assert.False(clock.TakePrompt(id));
        fixture.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(clock.TakePrompt(id));
        Assert.False(clock.TakePrompt(id));
        clock.Apply(id, 2, "quiet");
        fixture.Clock.Advance(TimeSpan.FromSeconds(29));
        Assert.False(clock.Inactive(id));
        fixture.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(clock.Inactive(id));
        clock.Stop();
        Assert.False(clock.Inactive(id));
    }

    [Theory]
    [InlineData("sound", "quiet", 1)]
    [InlineData("sound", "quiet", 120)]
    [InlineData("speaking", "listening", 10)]
    [InlineData("input-start", "input-stop", 5)]
    public void ActivityAtEightyNine_CancelsPromptAndOldCutoff(string start, string stop, int duration)
    {
        var fixture = new CallFixture();
        var clock = new LessonClock(fixture.Clock);
        var id = clock.Begin();
        clock.Apply(id, 1, "connected");
        fixture.Clock.Advance(TimeSpan.FromSeconds(89));
        Assert.True(clock.TakePrompt(id));
        clock.Apply(id, 2, start);
        Assert.False(clock.PromptActive);
        fixture.Clock.Advance(TimeSpan.FromSeconds(duration));
        Assert.False(clock.Inactive(id));
        clock.Apply(id, 3, stop);
        fixture.Clock.Advance(TimeSpan.FromSeconds(59));
        Assert.False(clock.TakePrompt(id));
        fixture.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(clock.TakePrompt(id));
    }

    [Fact]
    public void MutedOutage_RequiresBothReconnectionAndConfirmedUnmute()
    {
        var fixture = new CallFixture();
        var clock = new LessonClock(fixture.Clock);
        var id = clock.Begin();
        clock.Apply(id, 1, "connected");
        fixture.Clock.Advance(TimeSpan.FromSeconds(60));
        Assert.True(clock.TakePrompt(id));
        clock.SetMuted(true, true);
        Assert.False(clock.PromptActive);
        clock.Apply(id, 2, "reconnecting");
        clock.Apply(id, 3, "connected");
        clock.SetMuted(false, false);
        fixture.Clock.Advance(TimeSpan.FromSeconds(120));
        Assert.False(clock.TakePrompt(id));
        Assert.False(clock.Inactive(id));
        clock.SetMuted(false, true);
        fixture.Clock.Advance(TimeSpan.FromSeconds(60));
        Assert.True(clock.TakePrompt(id));
        clock.Apply(id, 4, "reconnecting");
        Assert.False(clock.PromptActive);
        clock.Begin();
        Assert.False(clock.TakePrompt(id));
    }
}
