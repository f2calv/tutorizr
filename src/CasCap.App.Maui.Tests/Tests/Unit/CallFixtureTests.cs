using CasCap.TestData;
using Xunit;

namespace CasCap.Tests.Unit;

/// <summary>Checks the audio trace preserves simultaneous requests and cancellation across virtual time jumps.</summary>
public sealed class CallFixtureTests
{
    [Fact]
    public void AudioTrace_CoincidentRequestsAndCancelledTimer()
    {
        var fixture = new CallFixture();
        var interval = TimeSpan.FromMinutes(5);
        using (fixture.Clock.CreateTimer(_ => fixture.RecordAudio("elapsed"), null, interval, interval))
        {
            fixture.Clock.Advance(interval);
            fixture.RecordAudio("countdown");
        }
        fixture.Clock.Advance(interval);

        Assert.Equal([(interval, "elapsed"), (interval, "countdown")], fixture.Audio);
    }
}
