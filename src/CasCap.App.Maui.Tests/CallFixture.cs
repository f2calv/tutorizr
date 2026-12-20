using Microsoft.Extensions.Time.Testing;
using System.Collections.Concurrent;

namespace CasCap.TestData;

/// <summary>Captures audio commands on the same virtual timeline used by the lesson.</summary>
internal sealed class CallFixture
{
    private readonly ConcurrentQueue<(TimeSpan At, string Cue)> _audio = new();
    private readonly long _origin;

    public CallFixture() => _origin = Clock.GetTimestamp();

    /// <summary>Gets the clock advanced by the scenario.</summary>
    public FakeTimeProvider Clock { get; } = new();

    /// <summary>Gets the audio requests in playback order, including duplicates.</summary>
    public IReadOnlyCollection<(TimeSpan At, string Cue)> Audio => _audio;

    public void RecordAudio(string cue) => _audio.Enqueue((Clock.GetElapsedTime(_origin), cue));
}
