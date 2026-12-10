using Microsoft.Maui.ApplicationModel.DataTransfer;

namespace CasCap.Pages;

/// <summary>Shows bounded setup, media and optional tool diagnostics without conversational data.</summary>
public sealed partial class TechnicalLogPage : ContentPage
{
    private readonly CallDiagnosticLog _log;
    private readonly ToolActivityLog _toolActivity;

    /// <summary>Initializes the page with the saved call diagnostics.</summary>
    public TechnicalLogPage(CallDiagnosticLog log, ToolActivityLog toolActivity)
    {
        ArgumentNullException.ThrowIfNull(log);
        _log = log;
        _toolActivity = toolActivity;
        InitializeComponent();
        ToolActivitySwitch.IsToggled = toolActivity.Enabled;
    }

    /// <inheritdoc/>
    protected override void OnAppearing()
    {
        base.OnAppearing();
        _log.Changed += OnLogChanged;
        _toolActivity.Changed += OnLogChanged;
        Refresh();
    }

    /// <inheritdoc/>
    protected override void OnDisappearing()
    {
        _log.Changed -= OnLogChanged;
        _toolActivity.Changed -= OnLogChanged;
        base.OnDisappearing();
    }

    private void OnLogChanged(object? sender, EventArgs e) => Dispatcher.Dispatch(Refresh);

    private void OnToolActivityToggled(object? sender, ToggledEventArgs e) => _toolActivity.Enabled = e.Value;

    private void OnClearClicked(object? sender, EventArgs e)
    {
        _log.Clear();
        _toolActivity.Clear();
    }

    private async void OnCopyClicked(object? sender, EventArgs e)
    {
        try
        {
            await Clipboard.Default.SetTextAsync(
                $"Call setup{Environment.NewLine}{LogLabel.Text}{Environment.NewLine}{Environment.NewLine}"
                + $"Audio diagnostics{Environment.NewLine}{MediaLogLabel.Text}{Environment.NewLine}{Environment.NewLine}"
                + $"Tool activity{Environment.NewLine}{ToolStatusLabel.Text}{Environment.NewLine}{ToolActivityLabel.Text}");
        }
        catch (InvalidOperationException)
        {
            await DisplayAlertAsync("Could not copy", "The clipboard is unavailable.", "OK");
        }
    }

    private void Refresh()
    {
        var text = string.Join(Environment.NewLine + Environment.NewLine, _log.GetEntries());
        var hasEntries = text.Length > 0;
        LogLabel.Text = hasEntries ? text : "No call setup results yet.";
        var media = string.Join(Environment.NewLine + Environment.NewLine, _log.GetMediaEntries());
        MediaLogLabel.Text = media.Length > 0 ? media : "No audio diagnostics yet.";
        ToolStatusLabel.Text = _toolActivity.Status;
        var activity = _toolActivity.GetText();
        ToolActivityLabel.Text = activity.Length > 0 ? activity : "No tool events received.";
        CopyLogButton.IsEnabled = hasEntries || media.Length > 0 || _toolActivity.HasEntries;
        ClearLogButton.IsEnabled = hasEntries || media.Length > 0 || _toolActivity.HasEntries;
    }
}
