using Microsoft.Maui.Storage;
using System.Text.Json;

namespace CasCap.Services;

/// <summary>Stores bounded, content-free setup and media diagnostics on the device.</summary>
public sealed class CallDiagnosticLog
{
    private const int Capacity = 25;
    private const int MediaCapacity = 200;
    private const string EntriesKey = nameof(CallDiagnosticLog);
    private const string MediaEntriesKey = EntriesKey + ".Media";
    private static readonly HashSet<string> MediaEvents =
    [
        "media-open", "media-closed", "media-error", "response-created", "response-done", "transcript-done",
        "audio-started", "audio-stopped", "audio-cleared", "speech-started", "provider-error",
        "playback-snapshot", "playback-playing", "playback-pause", "playback-waiting", "playback-stalled",
        "playback-ended", "playback-error", "connection-state", "track-attached", "track-mute",
        "track-unmute", "track-ended", "microphone-state", "foreground-state",
        "quality", "quality-degraded", "quality-recovered", "stats-unavailable", "stats-recovered",
    ];
    private static readonly string[] NumericFields =
    [
        "call", "elapsedMs", "response", "item", "bufferElapsedMs", "volume", "readyState", "errorCode",
        "streams", "packetsReceived", "packetsLost", "concealedSamples", "totalSamplesReceived",
        "totalSamplesDuration", "jitterMs", "bufferDelayMs", "sampleAgeMs",
    ];
    private static readonly string[] BooleanFields =
    [
        "microphoneMuted", "paused", "outputMuted", "matchingStart", "trackMuted", "trackLive", "foreground",
    ];
    private readonly IPreferences _preferences;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CallDiagnosticLog> _logger;
    private readonly Queue<string> _entries;
    private readonly Queue<string> _mediaEntries;

    /// <summary>Loads the saved bounded diagnostics.</summary>
    /// <param name="preferences">The device preference store.</param>
    /// <param name="timeProvider">The clock used to timestamp diagnostics.</param>
    /// <param name="logger">Receives content-free summaries and warning events.</param>
    public CallDiagnosticLog(IPreferences preferences, TimeProvider timeProvider, ILogger<CallDiagnosticLog> logger)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        _preferences = preferences;
        _timeProvider = timeProvider;
        _logger = logger;
        _entries = new Queue<string>(preferences.Get(EntriesKey, string.Empty)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries).TakeLast(Capacity));
        _mediaEntries = new Queue<string>(preferences.Get(MediaEntriesKey, string.Empty)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries).TakeLast(MediaCapacity));
    }

    /// <summary>Occurs when a diagnostic entry is added or the log is cleared on the UI thread.</summary>
    public event EventHandler? Changed;

    /// <summary>Returns the current entries, newest first.</summary>
    public IEnumerable<string> GetEntries() => _entries.Reverse();

    /// <summary>Returns saved media events, newest first, without provider identifiers or payloads.</summary>
    public IEnumerable<string> GetMediaEntries() => _mediaEntries.Reverse();

    /// <summary>Records only allowlisted event names, finite measurements and closed status values from the web view.</summary>
    public void RecordMedia(JsonElement message)
    {
        if (!message.TryGetProperty("event", out var name) || name.ValueKind != JsonValueKind.String
            || name.GetString() is not { } eventName || !MediaEvents.Contains(eventName))
        {
            if (_logger.IsEnabled(LogLevel.Warning))
                _logger.LogWarning("{ClassName} rejected an invalid media diagnostic event", nameof(CallDiagnosticLog));
            return;
        }
        var fields = new List<string>();
        AddNumericFields(message, fields);
        AddBooleanFields(message, fields);
        var statusName = message.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.String
            ? status.GetString() : null;
        if (statusName is "completed" or "cancelled" or "failed" or "incomplete" or "unknown"
                or "new" or "connecting" or "connected" or "disconnected" or "closed")
            fields.Add($"status={statusName}");

        var level = GetMediaLevel(eventName, statusName);
        var details = string.Join(" ", fields);
        if (_mediaEntries.Count == MediaCapacity)
            _mediaEntries.Dequeue();
        _mediaEntries.Enqueue(FormattableString.Invariant(
            $"{_timeProvider.GetUtcNow():yyyy-MM-dd HH:mm:ss.fff} UTC | {level} | {eventName} | {details}"));
        _preferences.Set(MediaEntriesKey, string.Join('\n', _mediaEntries));
        if (_logger.IsEnabled(level))
            _logger.Log(level, "{ClassName} media event {EventName}: {DiagnosticDetails}",
                nameof(CallDiagnosticLog), eventName, details);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static void AddNumericFields(JsonElement message, List<string> fields)
    {
        foreach (var field in NumericFields)
            if (message.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.Number
                && value.TryGetDouble(out var number) && double.IsFinite(number)
                && (number >= 0 || field == "packetsLost"))
                fields.Add(FormattableString.Invariant($"{field}={number:F3}"));
    }

    private static void AddBooleanFields(JsonElement message, List<string> fields)
    {
        foreach (var field in BooleanFields)
            if (message.TryGetProperty(field, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                fields.Add($"{field}={value.GetBoolean()}");
    }

    private static LogLevel GetMediaLevel(string eventName, string? statusName) =>
        eventName switch
        {
            "quality-degraded" or "media-error" or "provider-error" or "playback-error"
                or "stats-unavailable" or "track-ended" => LogLevel.Warning,
            "response-done" when statusName is "failed" or "incomplete" => LogLevel.Warning,
            "connection-state" when statusName is "failed" or "disconnected" => LogLevel.Warning,
            "media-closed" or "quality-recovered" or "stats-recovered" => LogLevel.Information,
            _ => LogLevel.Debug,
        };

    /// <summary>Records a client-side call setup outcome without exception messages or response bodies.</summary>
    public void RecordSetup(bool resume, bool retain, TimeSpan elapsed, string stage, string outcome, Exception? error = null)
    {
        var mode = resume ? "Resume" : retain ? "New (retained)" : "New (not retained)";
        var details = error switch
        {
            HttpRequestException { StatusCode: { } status } => $" | HTTP {(int)status} ({status})",
            HttpRequestException request => $" | {request.HttpRequestError}",
            not null => $" | {error.GetType().Name}",
            _ => string.Empty,
        };
        if (_entries.Count == Capacity)
            _entries.Dequeue();
        _entries.Enqueue(FormattableString.Invariant(
            $"{_timeProvider.GetUtcNow():yyyy-MM-dd HH:mm:ss} UTC | {mode} | {stage} | {elapsed.TotalSeconds:F1}s | {outcome}{details}"));
        _preferences.Set(EntriesKey, string.Join('\n', _entries));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Clears the saved diagnostics.</summary>
    public void Clear()
    {
        _entries.Clear();
        _mediaEntries.Clear();
        _preferences.Remove(EntriesKey);
        _preferences.Remove(MediaEntriesKey);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
