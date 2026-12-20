using CasCap.Services;
using CasCap.TestData;
using Xunit;

namespace CasCap.Tests.Unit;

/// <summary>Exercises setup-inclusive limits with no live provider.</summary>
public sealed class MandatoryStopTests
{
    [Fact]
    public void TwelveMinuteLesson_CountsDownUnderTutorPlaybackAndResetsOnlyOnNewCall()
    {
        var time = new CallFixture().Clock;
        var clock = new LessonClock(time);
        var id = clock.Begin();
        clock.Anchor(id, time.GetTimestamp(), TimeSpan.FromMinutes(12));
        clock.Apply(id, 1, "connected");
        clock.Apply(id, 2, "speaking");
        List<int> cues = [];
        for (var second = 1; second <= 720; second++)
        {
            time.Advance(TimeSpan.FromSeconds(1));
            if (clock.TakeCountdown(id))
                cues.Add(second);
        }
        Assert.Equal([660, 690, 705, 710, 715, 716, 717, 718, 719], cues);
        Assert.True(clock.DeadlineDue);
        clock.Stop();
        time.Advance(TimeSpan.FromDays(7));
        Assert.False(clock.Connected);
        var next = clock.Begin();
        Assert.NotEqual(id, next);
        Assert.False(clock.Apply(id, 3, "connected"));
        Assert.Equal(TimeSpan.Zero, clock.Elapsed);
        Assert.Null(clock.Remaining);
    }

    [Theory]
    [InlineData(true, true, true, true)]
    [InlineData(false, true, true, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, false, false)]
    public void Continue_RequiresCurrentConsentAndEligibleText(bool consent, bool currentTerms, bool eligible, bool expected)
    {
        Assert.Equal(expected, LessonControls.CanContinue(consent, currentTerms, eligible));
    }

    [Fact]
    public async Task ConservativeStop_OnlyPollsUntilTheOriginalBudgetExpires()
    {
        var time = new CallFixture().Clock;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10), time);
        var polls = 0;
        var pending = LessonControls.SettleAsync<string>(time, true,
            () => throw new InvalidOperationException("Must not send learner End."),
            () =>
            {
                polls++;
                return Task.FromResult<string?>(null);
            }, deadline.Token);
        Assert.Equal(1, polls);
        time.Advance(TimeSpan.FromSeconds(10));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    [Fact]
    public async Task PendingEnd_SubmitsOnceAndReadsTheAuthoritativeReason()
    {
        var time = new CallFixture().Clock;
        var submissions = 0;
        var result = LessonControls.SettleAsync<string>(time, false,
            () =>
            {
                submissions++;
                return Task.FromResult<string?>(null);
            }, () => Task.FromResult<string?>("MaximumDuration"), TestContext.Current.CancellationToken);
        time.Advance(TimeSpan.FromMilliseconds(250));
        Assert.Equal("MaximumDuration", await result);
        Assert.Equal(1, submissions);
    }

    [Fact]
    public void FractionalDeadline_InterruptsPlaybackWithoutWaitingForTheNextTick()
    {
        var time = new CallFixture().Clock;
        var clock = new LessonClock(time);
        var id = clock.Begin();
        clock.Anchor(id, time.GetTimestamp(), TimeSpan.FromMilliseconds(1500));
        clock.Apply(id, 1, "connected");
        clock.Apply(id, 2, "speaking");
        var stopped = false;
        clock.Schedule(generation =>
        {
            if (clock.DeadlineDue && generation == id)
            {
                stopped = true;
                clock.Stop();
            }
        });
        time.Advance(TimeSpan.FromMilliseconds(1499));
        Assert.False(stopped);
        time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(stopped);
        Assert.False(clock.OutputPlaying);
        Assert.False(clock.IsRunning);
    }

    [Fact]
    public void Countdown_ReplacesPeriodicAndDoesNotRepeat()
    {
        var time = new CallFixture().Clock;
        var clock = new LessonClock(time);
        var id = clock.Begin();
        clock.Anchor(id, time.GetTimestamp(), TimeSpan.FromSeconds(360));
        clock.Apply(id, 1, "connected");
        List<int> cues = [];
        for (var left = 359; left >= 0; left--)
        {
            time.Advance(TimeSpan.FromSeconds(1));
            var warning = clock.TakeCountdown(id);
            if (warning)
                cues.Add(left);
            Assert.False(clock.TakePeriodic(id, warning));
            Assert.False(clock.TakeCountdown(id));
        }
        Assert.Equal([60, 30, 15, 10, 5, 4, 3, 2, 1], cues);
        Assert.True(clock.DeadlineDue);
        Assert.False(clock.Inactive(id));
    }

    [Fact]
    public void ShortSetupAndReconnect_SkipMissedWarnings()
    {
        var time = new CallFixture().Clock;
        var clock = new LessonClock(time);
        var id = clock.Begin();
        var sent = time.GetTimestamp();
        time.Advance(TimeSpan.FromSeconds(5));
        clock.Anchor(id, sent, TimeSpan.FromSeconds(20));
        clock.Apply(id, 1, "connected");
        Assert.True(clock.TakeCountdown(id));
        clock.Apply(id, 2, "reconnecting");
        time.Advance(TimeSpan.FromSeconds(9));
        clock.Apply(id, 3, "connected");
        Assert.False(clock.TakeCountdown(id));
        time.Advance(TimeSpan.FromSeconds(1));
        Assert.True(clock.TakeCountdown(id));
        clock.Stop();
        Assert.False(clock.TakeCountdown(id));
        Assert.False(clock.IsRunning);
    }
}
