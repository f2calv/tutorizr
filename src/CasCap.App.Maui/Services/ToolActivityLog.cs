using CasCap.AgentRuntime.Contracts.V1;
using CasCap.AgentRuntime.Contracts.V1.Constants;

namespace CasCap.Services;

/// <summary>Bounded, in-memory tool metadata for the latest opted-in call, separate from saved setup diagnostics.</summary>
public sealed class ToolActivityLog
{
    private const int Capacity = 100;
    private readonly Lock _gate = new();
    private readonly Queue<RealtimeToolActivityEntry> _entries = new();
    private long _lastSequence;
    private string _status = "Tool activity is off. Enable it before starting a call.";

    /// <summary>Gets or sets the opt-in choice for the next call; defaults to off on every app launch.</summary>
    public bool Enabled { get; set; }

    /// <summary>Occurs when metadata changes; subscribers dispatch to their UI thread.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the monitoring state without response bodies or exception details.</summary>
    public string Status
    {
        get { lock (_gate) return _status; }
    }

    /// <summary>Gets whether metadata is available to copy or clear.</summary>
    public bool HasEntries
    {
        get { lock (_gate) return _entries.Count > 0; }
    }

    /// <summary>Starts a new call's view without retaining previous call identifiers or metadata.</summary>
    public void Begin()
    {
        lock (_gate)
        {
            _entries.Clear();
            _lastSequence = 0;
            _status = "Waiting for runtime-confirmed tool activity...";
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Applies an ordered snapshot, ignoring repeated or older snapshots from other replicas.</summary>
    public void Apply(RealtimeToolActivityResponse response)
    {
        lock (_gate)
        {
            foreach (var entry in response.Entries.Where(entry => entry.Sequence > _lastSequence).OrderBy(entry => entry.Sequence))
            {
                if (_entries.Count == Capacity)
                    _entries.Dequeue();
                _entries.Enqueue(entry);
                _lastSequence = entry.Sequence;
            }
            _status = response.Completed
                ? response.Incomplete ? "Call ended without a final runtime snapshot. Activity may be incomplete."
                    : "Call ended. Final runtime activity received."
                : "Monitoring runtime tool activity.";
            if (response.DroppedEvents > 0)
                _status += " Older events may be omitted (100-event runtime limit).";
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Sets a fixed diagnostic state; never pass remote content or exception messages.</summary>
    public void SetStatus(string status)
    {
        lock (_gate)
            _status = status;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Formats the latest call's payload-free events in execution order.</summary>
    public string GetText()
    {
        lock (_gate)
            return string.Join(Environment.NewLine, _entries.Select(Format));
    }

    /// <summary>Clears local events without replaying them on the next poll or deleting server-side data.</summary>
    public void Clear()
    {
        lock (_gate)
            _entries.Clear();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static string Format(RealtimeToolActivityEntry entry)
    {
        var offset = TimeSpan.FromMilliseconds(entry.OffsetMilliseconds);
        var status = entry.Status switch
        {
            RealtimeToolActivityStatus.Started => "started",
            RealtimeToolActivityStatus.Succeeded => "succeeded",
            RealtimeToolActivityStatus.Failed => "failed",
            RealtimeToolActivityStatus.TimedOut => "timed out",
            RealtimeToolActivityStatus.Cancelled => "cancelled",
            RealtimeToolActivityStatus.Rejected => "rejected (not allowlisted)",
            RealtimeToolActivityStatus.InvalidArguments => "failed (invalid arguments)",
            _ => "unknown outcome",
        };
        var duration = entry.DurationMilliseconds is { } elapsed ? $" | {elapsed} ms" : string.Empty;
        return $"{(int)offset.TotalMinutes:00}:{offset.Seconds:00} | #{entry.Invocation} {entry.ToolName} | {status}{duration}";
    }
}
