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
    private ITimer? _timer;
    private ITimer? _expiry;
    private long? _quietSince;
    internal bool PromptActive { get; private set; }
    internal bool AudioAvailable { get; private set; }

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
        AudioAvailable = true;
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
        _expiry?.Change(Remaining!.Value, Timeout.InfiniteTimeSpan);
    }

    internal void Schedule(Action<int> tick)
    {
        var generation = Generation;
        _timer ??= time.CreateTimer(_ => tick(generation), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
        if (Remaining is { } left)
            _expiry ??= time.CreateTimer(_ => tick(generation), null, left, Timeout.InfiniteTimeSpan);
    }

    private void UpdateQuiet()
    {
        if (_active && Connected && AudioAvailable && !Muted && !InputSpeaking && !OutputPlaying && !ExternalSound)
            _quietSince ??= time.GetTimestamp();
        else
        {
            _quietSince = null;
            PromptActive = false;
        }
    }

    internal bool DeadlineDue => Remaining <= TimeSpan.Zero;

    internal bool Inactive(int generation) => !DeadlineDue && generation == Generation && _quietSince is { } start
        && time.GetElapsedTime(start) >= TimeSpan.FromSeconds(90);

    internal bool TakePrompt(int generation)
    {
        if (generation != Generation || DeadlineDue || PromptActive || _quietSince is not { } start
            || time.GetElapsedTime(start).TotalSeconds is < 60 or >= 90)
            return false;
        PromptActive = true;
        return true;
    }

    internal int? CountdownSeconds => Remaining is { TotalSeconds: > 0 and <= 60 } remaining
        ? (int)Math.Ceiling(remaining.TotalSeconds) : null;

    internal bool TakeCountdown(int generation)
    {
        var seconds = CountdownSeconds;
        if (seconds is not (60 or 30 or 15 or 10 or 5 or 4 or 3 or 2 or 1))
            return false;
        return AdvanceCue(generation, true, 60 - seconds.Value) && AudioAvailable;
    }

    internal bool TakePeriodic(int generation, bool countdownDue = false)
    {
        var seconds = (int)Elapsed.TotalSeconds;
        return seconds >= 300 && AdvanceCue(generation, false, seconds / 300)
            && seconds % 300 < 2 && !countdownDue && AudioAvailable && Remaining != TimeSpan.Zero;
    }

    internal void LoseRoute()
    {
        AudioAvailable = false;
        OutputPlaying = false;
        SetMuted(true, confirmed: false);
    }

    internal void RestoreRoute() => AudioAvailable = true;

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
        UpdateQuiet();
    }

    internal bool Apply(int generation, long sequence, string? value)
    {
        if (!_active || generation != Generation || sequence <= _sequence)
            return false;
        _sequence = sequence;
        switch (value)
        {
            case "connected":
                if (_connectedAt.HasValue && !Connected)
                    LastPeriodicIndex = Math.Max(LastPeriodicIndex, (int)Elapsed.TotalMinutes / 5);
                _connectedAt ??= time.GetTimestamp();
                Connected = true;
                break;
            case "reconnecting":
                Connected = InputSpeaking = OutputPlaying = ExternalSound = false;
                break;
            case "speaking": OutputPlaying = AudioAvailable; break;
            case "listening": OutputPlaying = false; break;
            case "input-start": InputSpeaking = !Muted && Connected; break;
            case "input-stop": InputSpeaking = false; break;
            case "sound": ExternalSound = !Muted && Connected; break;
            case "quiet": ExternalSound = false; break;
            case "failed" or "suspended": Connected = false; break;
            default: return false;
        }
        UpdateQuiet();
        return true;
    }

    internal void Stop()
    {
        if (!_active)
            return;
        _timer?.Dispose();
        _timer = null;
        _expiry?.Dispose();
        _expiry = null;
        _elapsed = Elapsed;
        _connectedAt = null;
        _active = Connected = InputSpeaking = OutputPlaying = ExternalSound = false;
        UpdateQuiet();
        Generation++;
    }
}
