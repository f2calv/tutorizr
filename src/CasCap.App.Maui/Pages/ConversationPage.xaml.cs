using CasCap.AgentRuntime.Contracts.V1;
using Microsoft.Identity.Client;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Graphics;
using System.Diagnostics;
using System.Net;
using System.Text.Json;

namespace CasCap.Pages;

/// <summary>Starts, mutes and ends a live tutor call and shows its state and transient transcript.</summary>
/// <remarks>
/// The hosted web view owns the microphone and WebRTC media; this page exchanges the SDP offer and answer with the
/// Agent Runtime, which applies the tutor's instructions and runs its tools.
/// </remarks>
public sealed partial class ConversationPage : ContentPage
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan MediaTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan HangUpTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan SpeechPaceTimeout = TimeSpan.FromSeconds(20);
    private const string MicrophonePulse = nameof(MicrophonePulse);
    private const string MediaFailureMessage =
        "Could not open the microphone or start call audio. Check the app's microphone permission.";

    private readonly TutorCallService _callService;
    private readonly ILogger<ConversationPage> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly VoiceCallPreferences _voicePreferences;
    private readonly CallDiagnosticLog _diagnosticLog;
    private readonly AgentSelection _agentSelection;
    private readonly TranscriptHistory _transcript = new();
    private readonly ReplyFeedbackStore _feedback;
    private LessonClock Clock => _callService.Clock;
    private readonly IDispatcherTimer _elapsedTimer;
    private TutorCallState _state = TutorCallState.Disconnected;
    private bool _muted;
    private bool _hearing;
    private bool _foreground = true;
    private bool _authenticating;
    private bool _backgroundCallActive;
    private bool _mediaOpen;
    private int _mediaGeneration;
    private bool _changingMute;
    private bool _changingSpeechPace;
    private int CallGeneration => Clock.Generation;
    private Button? _selectedPaceButton;
    private CancellationTokenSource? _connecting;
    private Task? _starting;
    private Task? _ending;
    private bool _selectionHeld;
    private string? _displayedAgentName;
    private Guid? _displayedConversation;

    /// <summary>Initializes a new instance of the <see cref="ConversationPage"/> class.</summary>
    /// <param name="callService">Starts and ends calls through the Agent Runtime.</param>
    /// <param name="logger">The page logger.</param>
    /// <param name="timeProvider">The device clock used to timestamp received transcripts.</param>
    /// <param name="voicePreferences">The saved voice preferences.</param>
    /// <param name="diagnosticLog">The local call setup log.</param>
    /// <param name="agentSelection">Coordinates the selected agent and active calls.</param>
    public ConversationPage(
        TutorCallService callService, ILogger<ConversationPage> logger, TimeProvider timeProvider,
        VoiceCallPreferences voicePreferences, CallDiagnosticLog diagnosticLog, AgentSelection agentSelection)
    {
        ArgumentNullException.ThrowIfNull(callService);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(timeProvider);

        InitializeComponent();
        _callService = callService;
        _logger = logger;
        _timeProvider = timeProvider;
        _feedback = new(System.IO.Path.Combine(FileSystem.AppDataDirectory, "reply-ratings"), timeProvider);
        _voicePreferences = voicePreferences;
        _diagnosticLog = diagnosticLog;
        _agentSelection = agentSelection;
        _elapsedTimer = Dispatcher.CreateTimer();
        _elapsedTimer.Interval = TimeSpan.FromSeconds(1);
        _elapsedTimer.Tick += (_, _) => UpdateElapsedTime();
        TranscriptView.ItemsSource = _transcript.Visible;
        Render();
    }

    /// <inheritdoc/>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            _feedback.Prune();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning("{ClassName} could not expire local ratings", nameof(ConversationPage));
        }
        try
        {
            var agentName = _callService.AgentName;
            _callService.RestoreConversation();
            if (_displayedAgentName is not null && (_displayedAgentName != agentName
                || _displayedConversation is not null && _displayedConversation != _callService.ConversationId))
                await ClearTranscriptAsync();
            _displayedAgentName = agentName;
            _eligible = false;
            _checked = false;
            Render();
        }
        catch (OptionsValidationException)
        {
            DetailLabel.Text = "Enter the tutor connection settings before starting a call.";
        }
    }

    /// <summary>Pauses microphone transmission during brief app switches without ending the current reply.</summary>
    /// <param name="foreground">Whether this app window is active.</param>
    public async Task SetForegroundAsync(bool foreground)
    {
        var changed = _foreground != foreground;
        _foreground = foreground;
        UpdateKeepAwake();
        if (!changed || _authenticating || _backgroundCallActive)
            return;
        if (!foreground && _state == TutorCallState.Connecting)
        {
            await FinishSuspendingAsync();
            return;
        }
        if (_state is not (TutorCallState.Listening or TutorCallState.Speaking or TutorCallState.Reconnecting))
            return;
        try
        {
            if (!await CallView.InvokeJavaScriptAsync(
                "setForeground", CallPageJsonContext.Default.Boolean, [foreground], [CallPageJsonContext.Default.Boolean])
                .WaitAsync(HangUpTimeout))
                await FinishSuspendingAsync();
        }
        catch (Exception ex) when (ex is TimeoutException or ObjectDisposedException or InvalidOperationException)
        {
            if (_logger.IsEnabled(Microsoft.Extensions.Logging.LogLevel.Warning))
                _logger.LogWarning("{ClassName} could not confirm the foreground microphone transition",
                    nameof(ConversationPage));
            await FinishSuspendingAsync();
        }
    }

    /// <summary>Ends media immediately when the window is destroyed.</summary>
    public async Task SuspendAsync()
    {
        _foreground = false;
        UpdateKeepAwake();
        // The system browser must be allowed to finish sign-in before the call opens its microphone.
        if (!_authenticating && _state is TutorCallState.Connecting or TutorCallState.Listening
            or TutorCallState.Speaking or TutorCallState.Reconnecting or TutorCallState.Disconnecting)
        {
            await FinishSuspendingAsync();
        }
    }

    /// <summary>Distinguishes an Android device lock from a brief switch to another app.</summary>
    public Task StopWindowAsync()
    {
        if (_backgroundCallActive)
            return Task.CompletedTask;
        var locked = false;
        CheckDeviceLocked(ref locked);
        return locked ? SuspendAsync() : SetForegroundAsync(false);
    }

    partial void CheckDeviceLocked(ref bool locked);

    private async Task FinishSuspendingAsync()
    {
        await EndCallAsync();
        DetailLabel.Text += _eligible
            ? " App is inactive. Press Resume when you return to continue your conversation."
            : " App is inactive. Start a new call when you return.";
        SetState(TutorCallState.Suspended);
    }

    private bool _eligible;
    private bool _checked;
    private bool _break;
    private bool _checking;

    private void OnFinishClicked(object? sender, EventArgs e)
    {
        _break = false;
        BreakNotice.IsVisible = false;
        Render();
    }

    private async void OnCheckResumeClicked(object? sender, EventArgs e) => await CheckResumeAsync();

    private async Task CheckResumeAsync()
    {
        if (_checking || !_callService.CanResume || !_voicePreferences.RetainNewCalls)
            return;
        _checking = true;
        _eligible = false;
        Render();
        var generation = CallGeneration;
        var agent = _callService.AgentName;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5), _timeProvider);
        try
        {
            var eligible = await _callService.CheckResumeAsync(_voicePreferences.RetainNewCalls, timeout.Token);
            if (generation != CallGeneration || agent != _callService.AgentName)
                return;
            _eligible = eligible;
            _checked = true;
            if (!eligible)
                DetailLabel.Text += " Saved text is unavailable for this account or tutor. Choose New lesson.";
        }
        catch (Exception ex) when (IsHandledSetupFailure(ex, "Resume"))
        {
            if (generation == CallGeneration && agent == _callService.AgentName)
                DetailLabel.Text += " Could not check saved text. Retry or choose New lesson.";
        }
        finally
        {
            _checking = false;
            Render();
        }
    }

    private async void OnStartClicked(object? sender, EventArgs e)
        => await BeginCallAsync(resume: false);

    private async void OnResumeClicked(object? sender, EventArgs e)
        => await BeginCallAsync(resume: true);

    private async Task BeginCallAsync(bool resume)
    {
        if (_checking || resume && !_eligible || _starting is { IsCompleted: false } || _ending is { IsCompleted: false })
            return;
        _break = _eligible = _checked = false;
        BreakNotice.IsVisible = false;
        _agentSelection.BeginCall();
        _selectionHeld = true;
        _starting = StartCallAsync(resume, _voicePreferences.RetainNewCalls);
        await _starting;
    }

    private async Task PrepareCallAsync(bool resume, CancellationToken token)
    {
        if (!resume && _transcript.HasMessages)
            await ClearTranscriptAsync();
        _authenticating = true;
        UpdateKeepAwake();
        try
        {
            await _callService.PrepareAsync(token);
        }
        finally
        {
            _authenticating = false;
            UpdateKeepAwake();
        }
    }

    private async Task ShowSavedMessagesAsync()
    {
        if (_transcript.HasMessages)
            await ClearTranscriptAsync();
        foreach (var message in _callService.SavedMessages)
            _transcript.Add(message);
        UpdateTranscriptActions();
    }

    private async Task<bool> ConfirmLessonLimitAsync(bool resume, bool retain, CancellationToken token)
    {
        var preview = await _callService.PreviewAsync(resume, retain, token);
        return preview is null || await DisplayAlertAsync("Lesson limit", preview, "Continue", "Cancel");
    }

    private async Task StartCallAsync(bool resume, bool retain)
    {
        var started = Stopwatch.GetTimestamp();
        var stage = "Sign-in";
        var outcome = "Setup failed";
        Exception? error = null;
        StopCallTimer();
        var generation = Clock.Begin();
        TimeNotice.IsVisible = AudioNotice.IsVisible = RestoreAudioButton.IsVisible = false;
        ElapsedLabel.IsVisible = false;
        DetailLabel.Text = "Signing in...";
        UpdateTranscriptActions();
        _muted = false;
        _mediaOpen = false;
        _changingSpeechPace = false;
        SelectPace(NormalPaceButton);
        SpeechPaceLabel.Text = "Starting pace: Normal";
        SetState(TutorCallState.Connecting);
        using var timeout = new CancellationTokenSource(ConnectTimeout);
        _connecting = timeout;
        try
        {
            await PrepareCallAsync(resume, timeout.Token);
            timeout.Token.ThrowIfCancellationRequested();
            if (!_foreground)
            {
                outcome = "App left the foreground";
                DetailLabel.Text = "Return to the app and connect when you are ready.";
                SetState(TutorCallState.Suspended);
                return;
            }
            stage = "Lesson limit";
            if (!await ConfirmLessonLimitAsync(resume, retain, timeout.Token))
            {
                Clock.Stop();
                DetailLabel.Text = "Call cancelled.";
                SetState(TutorCallState.Disconnected);
                return;
            }
            timeout.Token.ThrowIfCancellationRequested();
            stage = "Background call service";
            _authenticating = true;
            try
            {
                _backgroundCallActive = await StartBackgroundCallAsync(timeout.Token);
            }
            finally
            {
                _authenticating = false;
                UpdateKeepAwake();
            }
            timeout.Token.ThrowIfCancellationRequested();
            if (!_foreground)
            {
                outcome = "App left the foreground";
                StopBackgroundCall();
                _backgroundCallActive = false;
                DetailLabel.Text = "Return to the app and connect when you are ready.";
                SetState(TutorCallState.Suspended);
                return;
            }
            stage = "Microphone and audio offer";
            var sameLesson = resume && _displayedConversation is not null
                && _displayedConversation == _callService.ConversationId;
            if (resume && !sameLesson)
                await ShowSavedMessagesAsync();
            DetailLabel.Text = "Opening microphone...";
            _mediaGeneration = generation;
            if (await CallView.InvokeJavaScriptAsync("createOffer", CallPageJsonContext.Default.String,
                [generation, sameLesson, retain], [CallPageJsonContext.Default.Int32,
                    CallPageJsonContext.Default.Boolean, CallPageJsonContext.Default.Boolean])
                .WaitAsync(MediaTimeout, timeout.Token) is not { } offer)
            {
                await FailAsync(MediaFailureMessage);
                return;
            }
            stage = "Agent Runtime call setup";
            DetailLabel.Text = resume ? "Resuming the conversation..." : "Connecting to the tutor...";
            var answer = await _callService.StartAsync(offer, timeout.Token, resume, retain);
            _displayedConversation = _callService.ConversationId;
            timeout.Token.ThrowIfCancellationRequested();
            if (answer is null)
            {
                outcome = "Voice call unavailable";
                await FailAsync("This tutor does not offer voice calls. Check the tutor name and its realtime settings.");
                return;
            }
            stage = "Audio connection";
            DetailLabel.Text = "Connecting audio...";
            ShowCountdown();
            if (_callService.Negotiated)
            {
                Clock.Schedule(id => Dispatcher.Dispatch(async () => await TickAsync(id)));
                _callService.Audio.Start(() => Dispatcher.Dispatch(async () => await LoseAudioAsync(generation)));
            }
            if (!await CallView.InvokeJavaScriptAsync(
                "acceptAnswer", CallPageJsonContext.Default.Boolean, [answer, generation, _callService.Negotiated],
                [CallPageJsonContext.Default.String, CallPageJsonContext.Default.Int32, CallPageJsonContext.Default.Boolean])
                .WaitAsync(MediaTimeout, timeout.Token))
            {
                await FailAsync(MediaFailureMessage);
                return;
            }
            timeout.Token.ThrowIfCancellationRequested();
            if (!_callService.Negotiated)
            {
                _mediaOpen = true;
                UpdateBackgroundCallMute(_muted);
            }
            SetState(TutorCallState.Listening);
            DetailLabel.Text = Clock.IsRunning ? string.Empty : "Waiting for audio connection...";
            outcome = "Setup completed";
        }
        catch (Exception ex) when (IsHandledSetupFailure(ex, stage))
        {
            error = ex;
            outcome = await HandleSetupFailureAsync(ex, resume, retain, outcome);
        }
        finally
        {
            _connecting = null;
            _diagnosticLog.RecordSetup(resume, retain, Stopwatch.GetElapsedTime(started), stage, outcome, error);
        }
    }

    private static bool IsHandledSetupFailure(Exception error, string stage) =>
        error is OptionsValidationException or MsalException or HttpRequestException or OperationCanceledException
            or TimeoutException or UnauthorizedAccessException or InvalidDataException or JsonException
        || (error is InvalidOperationException && stage == "Background call service");

    private async Task<string> HandleSetupFailureAsync(Exception error, bool resume, bool retain, string outcome)
    {
        if (error is OperationCanceledException)
            return await HandleSetupCancellationAsync(outcome);
        await FailAsync(error switch
        {
            OptionsValidationException => "Tutor settings are incomplete. Enter them on the Settings tab, in user secrets on Windows, or in the Windows Debug client's appsettings.Local.Development.json.",
            MsalException => "Sign-in failed or was cancelled.",
            HttpRequestException { StatusCode: HttpStatusCode.Conflict } when _callService.Reviewed
                => "The lesson limit or eligibility changed. Start again to review it.",
            HttpRequestException request => GetRuntimeSetupFailureMessage(request, resume, retain),
            TimeoutException => MediaFailureMessage,
            UnauthorizedAccessException => "Microphone permission is needed to start a lesson.",
            InvalidOperationException => "Could not start the Android background lesson. Return to the app and try again.",
            _ => "The call setup response could not be read. See Technical Log for details.",
        });
        return outcome;
    }

    private static string GetRuntimeSetupFailureMessage(HttpRequestException error, bool resume, bool retain) =>
        error.StatusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "Your account is not allowed to start tutor calls.",
            HttpStatusCode.TooManyRequests => "The tutor is busy with other calls; please try again shortly.",
            HttpStatusCode.Conflict when resume => "Saved text is unavailable or the tutor policy changed. Check the saved lesson again or choose New.",
            HttpStatusCode.Conflict when retain => "The runtime rejected retention for this new call. "
                + "Check tutor capabilities in Settings, or turn retention off and try New.",
            _ => "Could not start the call through the Agent Runtime. See Technical Log for details.",
        };

    private async Task<string> HandleSetupCancellationAsync(string outcome)
    {
        if (_state == TutorCallState.Disconnecting)
            return "Setup cancelled";
        await FailAsync("Connecting took too long; please try again.");
        return outcome;
    }

    private async void OnCopyErrorClicked(object? sender, EventArgs e)
        => await CopyTextAsync(DetailLabel.Text);

    private async void OnCopyMessageClicked(object? sender, EventArgs e)
    {
        if (sender is ImageButton { BindingContext: TranscriptMessage message })
            await CopyTextAsync(message.Text);
    }

    private async void OnCopyConversationClicked(object? sender, EventArgs e)
    {
        if (_transcript.Visible.Count > 0)
            await CopyTextAsync(string.Join(Environment.NewLine + Environment.NewLine,
                _transcript.Visible.Select(message => message.Text)));
    }

    private void OnShowLearnerTranscriptToggled(object? sender, ToggledEventArgs e)
    {
        _transcript.ShowLearner = e.Value;
        UpdateTranscriptActions();
    }

    private async void OnRatingClicked(object? sender, EventArgs e)
    {
        if (sender is not ImageButton { BindingContext: TranscriptMessage { CanRate: true } message, CommandParameter: string rating })
            return;
        var helpful = rating == "up";
        if (!_feedback.TrySave(message, helpful))
            await DisplayAlertAsync("Rating not saved", "Could not save this rating on your device. Try again.", "OK");
        else
            SemanticScreenReader.Default.Announce(helpful ? "Rated helpful" : "Rated unhelpful");
    }

    private async void OnReplayClicked(object? sender, EventArgs e)
    {
        if (sender is not ImageButton { BindingContext: TranscriptMessage { CanReplay: true, ResponseId: { } responseId } message }
            || !_transcript.Visible.Contains(message))
            return;
        var generation = CallGeneration;
        if (!_mediaOpen)
        {
            await DisplayAlertAsync("Replay paused", "Resume the lesson to replay this clip.", "OK");
            return;
        }
        if (message.ReplayState != "playing" && (Clock.InputSpeaking || Clock.ExternalSound))
        {
            await DisplayAlertAsync("Microphone active", "Finish speaking or mute before replaying a clip.", "OK");
            return;
        }
        try
        {
            if (await CallView.InvokeJavaScriptAsync("toggleReplay", CallPageJsonContext.Default.Boolean,
                [responseId, generation, message.Generation], [CallPageJsonContext.Default.String,
                    CallPageJsonContext.Default.Int32, CallPageJsonContext.Default.Int32])
                .WaitAsync(HangUpTimeout))
                return;
        }
        catch (Exception ex) when (ex is InvalidOperationException or JsonException or TimeoutException)
        {
            _logger.LogWarning("{ClassName} could not confirm replay", nameof(ConversationPage));
        }
        if (generation == CallGeneration)
            await DisplayAlertAsync("Replay unavailable", "Wait for live audio to finish or choose another clip.", "OK");
    }

    private async void OnClearMessagesClicked(object? sender, EventArgs e) => await ClearTranscriptAsync();

    private async Task ClearTranscriptAsync()
    {
        _transcript.Clear();
        UpdateTranscriptActions();
        if (!await ReleaseMediaAsync(_mediaGeneration, "clearReplies"))
            await DisplayAlertAsync("Audio cleanup not confirmed", "Close the app to release the remaining audio.", "OK");
    }

    private void UpdateTranscriptActions()
    {
        CopyConversationItem.IsEnabled = _transcript.Visible.Count > 0;
        ClearMessagesItem.IsEnabled = _transcript.HasMessages;
    }

    private async Task CopyTextAsync(string text)
    {
        try
        {
            await Clipboard.Default.SetTextAsync(text);
        }
        catch (InvalidOperationException)
        {
            await DisplayAlertAsync("Could not copy", "The clipboard is unavailable.", "OK");
        }
    }

    private async void OnMuteClicked(object? sender, EventArgs e) => await ToggleMuteAsync();

    private async Task ToggleMuteAsync()
    {
        if (_changingMute || !_mediaOpen
            || _state is not (TutorCallState.Connecting or TutorCallState.Listening or TutorCallState.Speaking
                or TutorCallState.Reconnecting))
            return;
        _changingMute = true;
        var generation = CallGeneration;
        try
        {
            var retry = _callService.PendingMute;
            var muted = retry || !_muted;
            if (!muted && !Clock.AudioAvailable)
                return;
            if (!muted && _callService.Negotiated)
            {
                _callService.Observe("unmuted");
                if (!await ConfirmAsync(generation) || !Clock.AudioAvailable || generation != CallGeneration)
                    return;
            }
            if (!await CallView.InvokeJavaScriptAsync(
                "setMuted", CallPageJsonContext.Default.Boolean, [muted, generation],
                [CallPageJsonContext.Default.Boolean, CallPageJsonContext.Default.Int32])
                .WaitAsync(HangUpTimeout))
                throw new InvalidOperationException("The call media did not accept the microphone change.");
            if (generation != CallGeneration)
                return;
            Clock.SetMuted(muted, confirmed: !muted || !_callService.Negotiated);
            if (muted)
                CancelPrompt();
            _muted = muted;
            UpdateBackgroundCallMute(muted);
            Render();
            if (muted && _callService.Negotiated)
            {
                if (!retry)
                    _callService.Observe("muted");
                if (!Clock.Connected)
                {
                    DetailLabel.Text = "Microphone muted. Tutor not notified yet.";
                    Render();
                    return;
                }
                if (await ConfirmAsync(generation) && generation == CallGeneration)
                {
                    Clock.SetMuted(true, confirmed: true);
                    DetailLabel.Text = string.Empty;
                    Render();
                }
            }
        }
        catch (Exception ex) when (ex is TimeoutException or ObjectDisposedException or InvalidOperationException)
        {
            if (generation != CallGeneration)
                return;
            if (_logger.IsEnabled(Microsoft.Extensions.Logging.LogLevel.Warning))
                _logger.LogWarning(ex, "{ClassName} could not confirm the microphone change", nameof(ConversationPage));
            await EndCallAsync();
            DetailLabel.Text = "Could not confirm the microphone state; the call ended.";
        }
        finally
        {
            _changingMute = false;
        }
    }

    private async void OnSpeechPaceClicked(object? sender, EventArgs e)
    {
        if (_changingSpeechPace || _state is not (TutorCallState.Listening or TutorCallState.Speaking)
            || sender is not Button button)
            return;

        var speed = button == SlowPaceButton ? 0.8 : button == FastPaceButton ? 1.2 : 1.0;
        var generation = CallGeneration;
        var previous = _selectedPaceButton;
        SelectPace(button);
        _changingSpeechPace = true;
        SpeechPaceLabel.Text = $"Requesting {button.Text} between replies...";
        Render();
        string? result = null;
        try
        {
            result = await CallView.InvokeJavaScriptAsync(
                "setSpeechSpeed", CallPageJsonContext.Default.String, [speed], [CallPageJsonContext.Default.Double])
                .WaitAsync(SpeechPaceTimeout);
        }
        catch (Exception ex) when (ex is TimeoutException or ObjectDisposedException or InvalidOperationException or JsonException)
        {
            if (_logger.IsEnabled(Microsoft.Extensions.Logging.LogLevel.Warning))
                _logger.LogWarning("{ClassName} could not confirm the speech pace change", nameof(ConversationPage));
        }
        if (generation != CallGeneration)
            return;

        _changingSpeechPace = false;
        if (result is "rejected" or "not-sent")
            SelectPace(previous);
        SpeechPaceLabel.Text = result switch
        {
            "confirmed" => $"Current pace: {button.Text}",
            "rejected" => $"The tutor rejected {button.Text}. Try again.",
            "not-sent" => $"Couldn't send {button.Text}. Try again between replies.",
            _ => $"Selected pace: {button.Text} (not verified)",
        };
        Render();
    }

    private void SelectPace(Button? button)
    {
        if (_selectedPaceButton is { } previous)
        {
            previous.ClearValue(Button.BorderColorProperty);
            previous.ClearValue(Button.BorderWidthProperty);
            previous.ClearValue(Button.FontAttributesProperty);
            previous.ClearValue(SemanticProperties.DescriptionProperty);
        }
        _selectedPaceButton = button;
        if (button is null)
            return;

        button.SetAppThemeColor(Button.BorderColorProperty, Colors.DarkSlateBlue, Colors.Lavender);
        button.BorderWidth = 3;
        button.FontAttributes = FontAttributes.Bold;
        SemanticProperties.SetDescription(button, $"{button.Text}, selected");
    }

    private async void OnEndClicked(object? sender, EventArgs e)
    {
        EndButton.IsEnabled = false;
        await EndCallAsync();
    }

    // Android raises web view messages on a background thread; the page may only be updated from the main thread.
    private async void OnCallViewRawMessageReceived(object? sender, HybridWebViewRawMessageReceivedEventArgs e)
    {
        if (e.Message is { } message)
            await Dispatcher.DispatchAsync(() => HandleCallViewMessageAsync(message));
    }

    private async Task HandleCallViewMessageAsync(string json)
    {
        using var message = JsonDocument.Parse(json);
        var root = message.RootElement;
        if (!root.TryGetProperty("generation", out var id) || !id.TryGetInt32(out var generation)
            || !root.TryGetProperty("sequence", out var order) || !order.TryGetInt64(out var sequence))
            return;
        var type = root.GetProperty("type").GetString();
        // Recorder completion and playback stop can arrive after the lesson clock has stopped.
        if (generation != (type == "replay" ? _mediaGeneration : CallGeneration))
            return;
        switch (type)
        {
            case "media-diagnostic":
                _diagnosticLog.RecordMedia(root);
                if (_callService.Negotiated && root.TryGetProperty("event", out var diagnostic)
                    && diagnostic.GetString() == "playback-error")
                    await LoseAudioAsync(generation);
                break;
            case "transcript":
                AddTranscript(root.GetProperty("speaker").GetString() == "tutor" ? "Tutor" : "You",
                    root.GetProperty("text").GetString() ?? string.Empty,
                    root.TryGetProperty("replyId", out var reply) ? reply.GetString() : null,
                    root.TryGetProperty("responseId", out var response) ? response.GetString() : null,
                    root.TryGetProperty("status", out var status) ? status.GetString() : null);
                break;
            case "replay":
                var responseId = root.GetProperty("responseId").GetString();
                var origin = root.GetProperty("origin").GetInt32();
                var item = _transcript.Visible.FirstOrDefault(m => m.IsTutor && m.Generation == origin && m.ResponseId == responseId);
                if (item is not null)
                    item.ReplayState = root.GetProperty("status").GetString();
                break;
            case "microphone" when Clock.Connected:
                var hearing = root.GetProperty("hearing").GetBoolean();
                if (Clock.Apply(generation, sequence, hearing ? "sound" : "quiet"))
                {
                    if (hearing)
                        CancelPrompt();
                    SetHearing(Clock.ExternalSound);
                }
                break;
            case "state" when _state is TutorCallState.Listening or TutorCallState.Speaking
                or TutorCallState.Reconnecting or TutorCallState.Connecting:
                var value = root.GetProperty("value").GetString();
                var wasConnected = Clock.Connected;
                var first = !Clock.IsRunning;
                if (Clock.Apply(generation, sequence, value))
                {
                    if (!Clock.PromptActive)
                        CancelPrompt();
                    if (value is "input-start" or "input-stop")
                        break;
                    if (_callService.Negotiated && value == "reconnecting" && wasConnected)
                        _callService.Observe("disconnected");
                    if (_callService.Negotiated && value == "connected" && !wasConnected)
                    {
                        _callService.Observe(first ? "connected" : "reconnected");
                        await TickAsync(generation);
                        if (generation != CallGeneration)
                            return;
                        if (!Clock.AudioAvailable && first)
                            _callService.Observe("muted");
                        if (!_callService.PendingMute && !await ConfirmAsync(generation) && !_callService.PendingMute)
                            return;
                        if (generation != CallGeneration || !Clock.Connected)
                            return;
                        _mediaOpen = true;
                        UpdateBackgroundCallMute(_muted);
                    }
                    await HandleMediaStateAsync(value);
                }
                break;
        }
    }

    private async Task<bool> ConfirmAsync(int generation)
    {
        var rejected = false;
        try
        {
            if (await _callService.ConfirmAsync() && generation == CallGeneration)
            {
                if (!Clock.Connected)
                    return false;
                if (Clock.DeadlineDue)
                {
                    await EndCallAsync();
                    return false;
                }
                ShowCountdown();
                if (await CallView.InvokeJavaScriptAsync("admit", CallPageJsonContext.Default.Boolean,
                    [generation], [CallPageJsonContext.Default.Int32]).WaitAsync(HangUpTimeout))
                    return generation == CallGeneration;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or TimeoutException
            or InvalidDataException or JsonException or InvalidOperationException)
        {
            rejected = ex is HttpRequestException { StatusCode: HttpStatusCode.UnprocessableEntity };
            if (_logger.IsEnabled(Microsoft.Extensions.Logging.LogLevel.Warning))
                _logger.LogWarning("{ClassName} could not confirm a lesson control: {Failure}", nameof(ConversationPage), ex.GetType().Name);
        }
        if (generation != CallGeneration)
            return false;
        if (_callService.PendingMute)
        {
            DetailLabel.Text = rejected ? "Microphone muted. Tutor not notified yet." : "Microphone muted. Tutor confirmation pending.";
            Render();
            return false;
        }
        await EndCallAsync();
        DetailLabel.Text = "The tutor could not confirm the connection. The call ended safely.";
        return false;
    }

    private async Task<bool> AudioCommandAsync(string command, bool value, int generation)
    {
        try
        {
            return await CallView.InvokeJavaScriptAsync(command, CallPageJsonContext.Default.Boolean,
                [value, generation], [CallPageJsonContext.Default.Boolean, CallPageJsonContext.Default.Int32]).WaitAsync(HangUpTimeout);
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or ObjectDisposedException)
        {
            if (_logger.IsEnabled(Microsoft.Extensions.Logging.LogLevel.Warning))
                _logger.LogWarning("{ClassName} could not confirm local audio", nameof(ConversationPage));
            return false;
        }
    }

    private CancellationTokenSource? _prompt;

    private void CancelPrompt()
    {
        QuietNotice.IsVisible = false;
        _prompt?.Cancel();
    }

    private async Task PromptAsync(int generation)
    {
        using var prompt = new CancellationTokenSource();
        _prompt = prompt;
        QuietNotice.IsVisible = true;
        AddTranscript("App", $"App: {QuietNotice.Text}");
        try
        {
            await _callService.Audio.PromptAsync(CallView, generation, prompt.Token);
        }
        catch (OperationCanceledException) when (prompt.IsCancellationRequested)
        {
            // Activity or teardown invalidated the notice.
        }
        catch (Exception ex) when (ex is NotSupportedException or InvalidOperationException or System.Runtime.InteropServices.COMException
            or IOException or TimeoutException or JsonException)
        {
            _logger.LogWarning(ex, "{ClassName} could not play the local prompt", nameof(ConversationPage));
            if (!prompt.IsCancellationRequested)
                await LoseAudioAsync(generation);
        }
        finally
        {
            if (_prompt == prompt)
                _prompt = null;
        }
    }

    private void ShowCountdown()
    {
        if (Clock.CountdownSeconds is not { } seconds)
            return;
        BreakNotice.Text = $"Required break in {seconds} seconds";
        BreakNotice.IsVisible = true;
    }

    private async Task TickAsync(int generation)
    {
        if (generation != CallGeneration || !_callService.Negotiated)
            return;
        if (Clock.DeadlineDue || Clock.Inactive(generation))
        {
            await EndCallAsync(inactivity: Clock.Inactive(generation));
            return;
        }
        if (!Clock.IsRunning)
            return;
        var prompt = Clock.TakePrompt(generation) ? PromptAsync(generation) : Task.CompletedTask;
        ShowCountdown();
        var countdown = Clock.TakeCountdown(generation);
        if (Clock.TakePeriodic(generation, countdown) || countdown)
        {
            if (!countdown)
            {
                TimeNotice.Text = $"{(int)Clock.Elapsed.TotalMinutes} minutes of practice";
                TimeNotice.IsVisible = true;
            }
            if (!await AudioCommandAsync("playCue", countdown, generation) && Clock.Connected)
                await LoseAudioAsync(generation);
        }
        await prompt;
    }

    private async Task LoseAudioAsync(int generation)
    {
        if (generation != CallGeneration || !Clock.AudioAvailable)
            return;
        Clock.LoseRoute();
        CancelPrompt();
        var closing = AudioCommandAsync("setRoute", false, generation);
        var notify = !_muted || _changingMute && !_callService.PendingMute;
        _muted = true;
        UpdateBackgroundCallMute(true);
        AudioNotice.Text = "Audio output changed or unavailable. Playback stopped and microphone muted.";
        AudioNotice.IsVisible = true;
        Render();
        if (Vibration.Default.IsSupported)
            Vibration.Default.Vibrate(TimeSpan.FromMilliseconds(180));
        if (!await closing)
        {
            if (generation == CallGeneration)
                await EndCallAsync();
            return;
        }
        if (generation != CallGeneration)
            return;
        RestoreAudioButton.IsVisible = true;
        if (notify && Clock.IsRunning)
        {
            _callService.Observe("muted");
            if (Clock.Connected && await ConfirmAsync(generation))
                Clock.SetMuted(true, confirmed: true);
            if (generation == CallGeneration)
                Render();
        }
    }

    private async void OnRestoreAudioClicked(object? sender, EventArgs e)
    {
        var generation = CallGeneration;
        if (!_mediaOpen || _changingMute)
            return;
        if (!await AudioCommandAsync("setRoute", true, generation))
        {
            if (generation == CallGeneration)
                AudioNotice.Text = "Playback is still unavailable. Check the output device and retry.";
            return;
        }
        if (generation != CallGeneration)
            return;
        Clock.RestoreRoute();
        AudioNotice.IsVisible = RestoreAudioButton.IsVisible = false;
        Render();
    }

    private async Task HandleMediaStateAsync(string? value)
    {
        if (value == "connected" && !_elapsedTimer.IsRunning)
        {
            _elapsedTimer.Start();
            ElapsedLabel.IsVisible = true;
            UpdateElapsedTime();
            if (!_callService.PendingMute)
                DetailLabel.Text = string.Empty;
        }
        if (value == "suspended")
            await FinishSuspendingAsync();
        else if (value == "failed")
            await EndCallAsync(connectionLost: true);
        else if (_state == TutorCallState.Connecting)
            return;
        else if (value == "reconnecting")
            SetState(TutorCallState.Reconnecting);
        else if (_state != TutorCallState.Reconnecting || value == "connected")
            SetState(value == "speaking" ? TutorCallState.Speaking : TutorCallState.Listening);
    }

    private void OnCallViewInitialized(object? sender, WebViewInitializedEventArgs e) => AllowMicrophone(e);

    /// <summary>Lets the hosted call page open the microphone.</summary>
    /// <param name="e">The platform web view initialization arguments.</param>
    partial void AllowMicrophone(WebViewInitializedEventArgs e);

    // Also runs when media drops, so the runtime's summary explains a hang-up it made itself.
    private Task EndCallAsync(bool connectionLost = false, bool inactivity = false)
    {
        if (_ending is not { IsCompleted: false })
            _ending = EndCallCoreAsync(connectionLost, inactivity);
        return _ending;
    }

    private async Task EndCallCoreAsync(bool connectionLost, bool inactivity)
    {
        var generation = CallGeneration;
        var negotiated = _callService.Negotiated;
        StopCallTimer();
        var wasActive = _state is TutorCallState.Listening or TutorCallState.Speaking or TutorCallState.Connecting
            or TutorCallState.Reconnecting;
        SetState(TutorCallState.Disconnecting);
        _mediaOpen = false;
        var closing = ReleaseMediaAsync(generation, negotiated ? "stopMedia" : "hangUp");
        if (_connecting is { } connecting)
            await connecting.CancelAsync();
        if (_starting is { IsCompleted: false } starting)
            await starting;
        var ending = _callService.EndAsync(CancellationToken.None, inactivity, connectionLost);
        var mediaStopped = await closing;
        if (!mediaStopped && negotiated)
            mediaStopped = await ReleaseMediaAsync(generation);
        StopBackgroundCall();
        _backgroundCallActive = false;
        if (wasActive)
            DetailLabel.Text = mediaStopped ? "Microphone off. End reason not yet confirmed."
                : "Microphone shutdown not confirmed. Close the app to stop capture.";
        RealtimeCallSummaryResponse? summary;
        try
        {
            summary = await ending;
        }
        finally
        {
            if (negotiated)
                mediaStopped = await ReleaseMediaAsync(generation) || mediaStopped;
        }
        if (wasActive && mediaStopped)
        {
            DetailLabel.Text = summary is null ? "Microphone off. End reason not yet confirmed." : Describe(summary);
            _break = summary?.EndReason == RealtimeCallEndReason.MaximumDuration;
            if (_break)
            {
                BreakNotice.Text = "Take a break. Continuing starts a new call.";
                BreakNotice.IsVisible = true;
                if (!_callService.CanResume || !_voicePreferences.RetainNewCalls)
                    DetailLabel.Text += " No saved lesson is enabled. Choose New lesson when ready.";
            }
            await CheckResumeAsync();
        }
        if (_state != TutorCallState.Error)
            SetState(TutorCallState.Disconnected);
    }

    private static string Describe(RealtimeCallSummaryResponse summary)
    {
        var ending = summary.EndReason switch
        {
            RealtimeCallEndReason.ClientRequested => "Call ended.",
#if DEBUG
            RealtimeCallEndReason.Inactivity => "The call ended after 90 seconds of quiet.",
#endif
            RealtimeCallEndReason.MaximumDuration => "The call reached its time limit.",
            RealtimeCallEndReason.HostShutdown => "The tutor service restarted and ended the call.",
            _ => "The call connection was lost.",
        };
        var cost = summary.EstimatedCost is { } estimate ? $", about {estimate.Amount:0.00} {estimate.Currency}" : string.Empty;
        return $"{ending} It lasted {summary.DurationSeconds / 60}:{summary.DurationSeconds % 60:00} and used "
            + $"{summary.Usage.TotalTokens:N0} tokens{cost}.";
    }

    private async Task FailAsync(string message)
    {
        var generation = CallGeneration;
        StopCallTimer();
        UpdateKeepAwake(ending: true);
        _mediaOpen = false;
        await ReleaseMediaAsync(generation);
        StopBackgroundCall();
        _backgroundCallActive = false;
        await _callService.EndAsync(CancellationToken.None);
        DetailLabel.Text = message;
        SetState(TutorCallState.Error);
    }

    private async Task<bool> ReleaseMediaAsync(int generation, string command = "hangUp")
    {
        try
        {
            if (await CallView.InvokeJavaScriptAsync(command, CallPageJsonContext.Default.Boolean,
                [generation], [CallPageJsonContext.Default.Int32]).WaitAsync(HangUpTimeout))
                return true;
            _logger.LogWarning("{ClassName} media cleanup rejected", nameof(ConversationPage));
        }
        catch (Exception ex) when (ex is TimeoutException or InvalidOperationException or JsonException)
        {
            // Ending the runtime call matters more than confirming the web view released the microphone.
            _logger.LogWarning(ex, "{ClassName} web view did not confirm media cleanup", nameof(ConversationPage));
        }
        return false;
    }

    private void AddTranscript(string speaker, string text, string? replyId = null, string? responseId = null, string? status = null)
    {
        _transcript.Add(new TranscriptMessage
        {
            Speaker = speaker,
            Text = text,
            Timestamp = _timeProvider.GetLocalNow(),
            IsLearner = speaker == "You",
            Generation = CallGeneration,
            ReplyId = replyId,
            ResponseId = responseId,
            ReplayState = status,
            DefinitionVersion = speaker == "Tutor" ? _callService.DefinitionVersion : null,
        });
        UpdateTranscriptActions();
    }

    private void StopCallTimer()
    {
        BreakNotice.IsVisible = false;
        CancelPrompt();
        RestoreAudioButton.IsVisible = TimeNotice.IsVisible = AudioNotice.IsVisible = false;
        _elapsedTimer.Stop();
        Clock.Stop();
        UpdateElapsedTime();
    }

    private void UpdateElapsedTime()
    {
        var elapsed = Clock.Elapsed;
        ElapsedLabel.Text = $"Call {(int)elapsed.TotalMinutes}:{elapsed.Seconds:00}";
        if (Clock.IsRunning && Clock.Remaining is { } left)
            ElapsedLabel.Text += $" | {(int)left.TotalMinutes}:{left.Seconds:00} left";
        SemanticProperties.SetDescription(ElapsedLabel, ElapsedLabel.Text);
    }

    private void SetState(TutorCallState state)
    {
        _state = state;
        if (_selectionHeld && state is TutorCallState.Disconnected or TutorCallState.Error or TutorCallState.Suspended)
        {
            _agentSelection.EndCall();
            _selectionHeld = false;
        }
        UpdateKeepAwake();
        if (state is not (TutorCallState.Listening or TutorCallState.Speaking))
            SetHearing(false);
        Render();
    }

    private void UpdateKeepAwake(bool ending = false) =>
        DeviceDisplay.Current.KeepScreenOn = !ending && _foreground && !_authenticating
            && _state is TutorCallState.Connecting or TutorCallState.Listening
                or TutorCallState.Speaking or TutorCallState.Reconnecting;

    private void SetHearing(bool hearing)
    {
        _hearing = hearing;
        this.AbortAnimation(MicrophonePulse);
        MicrophoneDot.Scale = 1;
        MicrophoneDot.Fill = new SolidColorBrush(hearing ? Colors.LimeGreen : Colors.Gray);
        if (hearing)
            new Animation(scale => MicrophoneDot.Scale = scale, 1, 1.5, Easing.SinInOut)
                .Commit(this, MicrophonePulse, length: 500, finished: (_, _) => MicrophoneDot.Scale = 1, repeat: () => _hearing);
        Render();
    }

    private void Render()
    {
        var active = _state is TutorCallState.Listening or TutorCallState.Speaking;
        StateLabel.Text = _muted && active ? $"{_state} (muted)" : _state.ToString();
        var idle = _state is TutorCallState.Disconnected or TutorCallState.Error or TutorCallState.Suspended;
        StartButton.IsEnabled = idle && !_checking;
        StartButton.Text = _break ? "New lesson" : "New";
        StartButton.IsVisible = !_break || !_eligible || !_voicePreferences.RetainNewCalls;
        FinishButton.IsVisible = idle && _break;
        CheckResumeButton.IsVisible = idle && !_checked && _callService.CanResume && _voicePreferences.RetainNewCalls;
        CheckResumeButton.IsEnabled = !_checking;
        ResumeButton.IsVisible = idle && _eligible && _voicePreferences.RetainNewCalls;
        ResumeButton.Text = _break ? "Continue lesson" : "Resume";
        ResumeButton.IsEnabled = StartButton.IsEnabled && ResumeButton.IsVisible;
        CopyErrorButton.IsVisible = _state == TutorCallState.Error;
        MuteButton.IsEnabled = active && _mediaOpen && (Clock.AudioAvailable || _callService.PendingMute);
        SpeechPaceControls.IsVisible = active || _state == TutorCallState.Reconnecting;
        SpeechPaceControls.IsEnabled = active && !_changingSpeechPace;
        MuteButton.Text = _callService.PendingMute ? "Retry" : _muted ? "Unmute" : "Mute";
        if (_mediaOpen && _backgroundCallActive)
            UpdateBackgroundCallMute(_muted);
        EndButton.IsEnabled = active || _state is TutorCallState.Connecting or TutorCallState.Reconnecting;
        MicrophoneIndicator.IsVisible = active;
        MicrophoneLabel.Text = _muted ? "Microphone muted" : _hearing ? "Hearing you" : "Microphone on, quiet";
        SemanticProperties.SetDescription(MicrophoneIndicator, MicrophoneLabel.Text);
    }

    private partial Task<bool> StartBackgroundCallAsync(CancellationToken cancellationToken);

    partial void StopBackgroundCall();

    partial void UpdateBackgroundCallMute(bool muted);
}
