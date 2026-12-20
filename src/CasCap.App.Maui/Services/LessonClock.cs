namespace CasCap.Services;

/// <summary>Tracks one call at a time on the call dispatcher, independently of UI refresh ticks.</summary>
public sealed class LessonClock(TimeProvider time)
{
    private long? _connectedAt;
    private long _sequence;
    private long _anchor;
    private TimeSpan? _allowance;
    private TimeSpan _elapsed;
    private bool _active;

    internal int Generation { get; private set; }
    internal bool IsRunning => _connectedAt.HasValue;
    internal bool Connected { get; private set; }
    internal bool OutputPlaying { get; private set; }
    internal bool InputSpeaking { get; private set; }
    internal bool ExternalSound { get; private set; }
    internal bool Muted { get; private set; }
    internal bool MuteConfirmed { get; private set; }
    internal int LastPeriodicIndex { get; private set; }
    internal int LastCountdownIndex { get; private set; }
    internal TimeSpan Elapsed => _connectedAt is { } start ? time.GetElapsedTime(start) : _elapsed;
    internal TimeSpan? Remaining => _allowance is { } limit
        ? TimeSpan.FromTicks(Math.Max(0, limit.Ticks - time.GetElapsedTime(_anchor).Ticks)) : null;

    internal int Begin()
    {
        Stop();
        _active = true;
        _elapsed = TimeSpan.Zero;
        _sequence = 0;
        _allowance = null;
        Muted = false;
        MuteConfirmed = true;
        LastPeriodicIndex = LastCountdownIndex = -1;
        return ++Generation;
    }

    internal void Anchor(int generation, long requestSent, TimeSpan serverRemaining)
    {
        if (!_active || generation != Generation)
            return;
        var now = time.GetTimestamp();
        var left = serverRemaining - time.GetElapsedTime(requestSent, now);
        if (_allowance is { } current && left >= current - time.GetElapsedTime(_anchor, now))
            return;
        _anchor = now;
        _allowance = left;
    }

    internal bool AdvanceCue(int generation, bool countdown, int index)
    {
        if (!_active || generation != Generation || index <= (countdown ? LastCountdownIndex : LastPeriodicIndex))
            return false;
        if (countdown)
            LastCountdownIndex = index;
        else
            LastPeriodicIndex = index;
        return Connected;
    }

    internal void SetMuted(bool muted, bool confirmed)
    {
        MuteConfirmed = confirmed;
        Muted = muted || !confirmed;
        if (Muted)
            InputSpeaking = ExternalSound = false;
    }

    internal bool Apply(int generation, long sequence, string? value)
    {
        if (!_active || generation != Generation || sequence <= _sequence)
            return false;
        _sequence = sequence;
        switch (value)
        {
            case "connected":
                _connectedAt ??= time.GetTimestamp();
                Connected = true;
                break;
            case "reconnecting":
                Connected = InputSpeaking = OutputPlaying = ExternalSound = false;
                break;
            case "speaking": OutputPlaying = true; break;
            case "listening": OutputPlaying = false; break;
            case "input-start": InputSpeaking = !Muted && Connected; break;
            case "input-stop": InputSpeaking = false; break;
            case "sound": ExternalSound = !Muted && Connected; break;
            case "quiet": ExternalSound = false; break;
            case "failed" or "suspended": break;
            default: return false;
        }
        return true;
    }

    internal void Stop()
    {
        if (!_active)
            return;
        _elapsed = Elapsed;
        _connectedAt = null;
        _active = Connected = InputSpeaking = OutputPlaying = ExternalSound = false;
        Generation++;
    }
}
