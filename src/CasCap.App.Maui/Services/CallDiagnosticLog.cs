using Microsoft.Maui.Storage;

namespace CasCap.Services;

/// <summary>Stores recent, privacy-safe call setup diagnostics on the device.</summary>
public sealed class CallDiagnosticLog
{
    private const int Capacity = 25;
    private const string EntriesKey = nameof(CallDiagnosticLog);
    private readonly IPreferences _preferences;
    private readonly Queue<string> _entries;

    /// <summary>Loads the saved call setup diagnostics.</summary>
    /// <param name="preferences">The device preference store.</param>
    public CallDiagnosticLog(IPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        _preferences = preferences;
        _entries = new Queue<string>(preferences.Get(EntriesKey, string.Empty)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries).TakeLast(Capacity));
    }

    /// <summary>Occurs when a call setup entry is added or the log is cleared on the UI thread.</summary>
    public event EventHandler? Changed;

    /// <summary>Returns the current entries, newest first.</summary>
    public IEnumerable<string> GetEntries() => _entries.Reverse();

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
            $"{DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm:ss} UTC | {mode} | {stage} | {elapsed.TotalSeconds:F1}s | {outcome}{details}"));
        _preferences.Set(EntriesKey, string.Join('\n', _entries));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Clears the saved diagnostics.</summary>
    public void Clear()
    {
        _entries.Clear();
        _preferences.Remove(EntriesKey);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
