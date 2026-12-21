namespace CasCap.Services;

/// <summary>Serializes observed transitions, retaining an uncertain mute ahead of any subsequent outage.</summary>
internal sealed class LessonControls(TimeProvider time)
{
    internal sealed record Change(int Sequence, string Kind, DateTimeOffset OccurredAtUtc, int? ElapsedMs);
    private readonly Queue<Change> _queue = new();
    private int _sequence;
    private long _mute;
    private long _outage;
    private Task? _sending;

    internal bool PendingMute => _queue.TryPeek(out var first) && first.Kind == "muted";
    internal bool Pending => _queue.Count != 0;

    internal static bool CanContinue(bool consent, bool currentTerms, bool eligible) =>
        consent && currentTerms && eligible;

    internal static async Task<T> SettleAsync<T>(TimeProvider clock, bool readOnly, Func<Task<T?>> end,
        Func<Task<T?>> read, CancellationToken token) where T : class
    {
        var summary = readOnly ? await read() : await end();
        while (summary is null)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(250), clock, token);
            summary = await read();
        }
        return summary;
    }

    internal void Observe(string kind)
    {
        var now = time.GetTimestamp();
        if (kind == "muted")
            _mute = now;
        if (kind == "disconnected")
            _outage = now;
        _queue.Enqueue(new(++_sequence, kind, time.GetUtcNow(), kind switch
        {
            "unmuted" => (int)time.GetElapsedTime(_mute, now).TotalMilliseconds,
            "reconnected" => (int)time.GetElapsedTime(_outage, now).TotalMilliseconds,
            _ => null,
        }));
    }

    internal Task DrainAsync(Func<Change, Task<bool>> send) =>
        _sending is { IsCompleted: false } ? _sending : _sending = SendAsync(send);

    private async Task SendAsync(Func<Change, Task<bool>> send)
    {
        while (_queue.TryPeek(out var request))
        {
            if (!await send(request))
                return;
            _queue.Dequeue();
        }
    }
}
