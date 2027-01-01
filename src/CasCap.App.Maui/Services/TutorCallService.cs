using CasCap.AgentRuntime.Client.Abstractions;
using CasCap.AgentRuntime.Contracts.V1;
using Microsoft.Maui.Storage;

namespace CasCap.Services;

/// <summary>
/// Starts and ends the learner's brokered voice call through the Agent Runtime. The runtime applies the tutor's
/// instructions and runs its tools; this client only exchanges the WebRTC offer and answer.
/// </summary>
/// <param name="clientFactory">
/// Creates the Agent Runtime client authenticated as the learner; deferred because creating it validates settings that a
/// first run on a device has not entered yet.
/// </param>
/// <param name="logger">The service logger.</param>
public sealed class TutorCallService(
    Func<IAgentRuntimeClient> clientFactory,
    Func<MsalAccessTokenProvider> tokenProviderFactory,
    ILogger<TutorCallService> logger,
    ToolActivityLog toolActivityLog,
    ToolActivityMonitor toolActivityMonitor,
    AgentSelection agentSelection,
    LessonClock clock,
    TimeProvider time,
    ILessonAudio audio)
{
    internal LessonClock Clock { get; } = clock;
    internal ILessonAudio Audio { get; } = audio;
    internal bool Negotiated => _controls is not null;
    internal string? DefinitionVersion { get; private set; }
    internal bool Reviewed { get; private set; }

    /// <summary>Gets the saved text read for the lesson being resumed; it stays in memory only.</summary>
    internal TranscriptMessage[] SavedMessages { get; private set; } = [];
    internal bool PendingMute => _controls?.PendingMute == true;
    private LessonControls? _controls;
    private CancellationTokenSource? _lifetime;
#if DEBUG
    private RealtimeLifecyclePolicy? _policy;
#endif

    internal async Task<bool> CheckResumeAsync(bool consent, CancellationToken token)
    {
#if DEBUG
        if (_conversationId is not { } id)
            return false;
        var result = await clientFactory().CheckRealtimeResumeAsync(AgentName, id, token);
        return LessonControls.CanContinue(consent, result?.RetentionLifetime == RealtimeCapabilitiesResponse.NoAgeExpiry,
            result is { ResumeEligible: true, RetentionAllowed: true });
#else
        await Task.CompletedTask;
        return false;
#endif
    }

    internal async Task<string?> PreviewAsync(bool resume, bool retain, CancellationToken token)
    {
#if DEBUG
        Reviewed = false;
        SavedMessages = [];
        RestoreConversation();
        var preview = resume && _conversationId is { } id
            ? await clientFactory().CheckRealtimeResumeAsync(
                AgentName, new RealtimeResumeCheckRequest { ConversationId = id, IncludeMessages = true }, token)
            : await clientFactory().GetRealtimeCapabilitiesAsync(AgentName, token);
        var currentTerms = preview?.RetentionLifetime == RealtimeCapabilitiesResponse.NoAgeExpiry;
        if (resume && !LessonControls.CanContinue(retain, currentTerms, preview is { ResumeEligible: true, RetentionAllowed: true })
            || retain && (!currentTerms || preview?.RetentionAllowed != true))
            throw new HttpRequestException("Saved lesson unavailable.", null, System.Net.HttpStatusCode.Conflict);
        SavedMessages = preview?.Messages?.Select(message => TranscriptMessage.FromSaved(message.Role, message.Text)).ToArray() ?? [];
        _policy = preview?.Lifecycle;
        if (_policy is { } policy)
        {
            if (policy.Version != 1 || policy.MaximumSeconds <= 0 || string.IsNullOrWhiteSpace(policy.PolicyRevision)
                || policy.LimitReason is not ("service" or "provider" or "agent"))
                throw new InvalidDataException("Unsupported call policy.");
            Reviewed = true;
            var allowance = TimeSpan.FromSeconds(policy.MaximumSeconds);
            return $"Up to {(int)allowance.TotalMinutes} min {allowance.Seconds} sec including setup ({policy.LimitReason} limit).";
        }
#else
        await Task.CompletedTask;
        if (retain || resume)
            throw new HttpRequestException("Retention requires an updated client.", null, System.Net.HttpStatusCode.Conflict);
#endif
        return null;
    }

    internal void Observe(string kind) => _controls?.Observe(kind);

    internal async Task<bool> ConfirmAsync()
    {
#if DEBUG
        if (_controls is { } controls && _callId is { } call && _lifetime is { } lifetime)
        {
            var token = lifetime.Token;
            await controls.DrainAsync(async change =>
            {
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
                deadline.CancelAfter(TimeSpan.FromSeconds(5));
                var result = await clientFactory().SendRealtimeLifecycleAsync(AgentName, call, new()
                {
                    Kind = change.Kind,
                    Sequence = change.Sequence,
                    OccurredAtUtc = change.OccurredAtUtc,
                    ElapsedMs = change.ElapsedMs,
                }, deadline.Token);
                token.ThrowIfCancellationRequested();
                if (result is null)
                    return false;
                if (result.AppliedSequence != change.Sequence
                    || (change.Kind is "muted" or "unmuted" && result.Muted != (change.Kind == "muted")))
                    throw new InvalidDataException("The microphone transition was not confirmed.");
                return true;
            });
            return !controls.Pending;
        }
#else
        await Task.CompletedTask;
#endif
        return true;
    }

    private static readonly TimeSpan EndTimeout = TimeSpan.FromSeconds(10);
    private string? _callId;
    private Guid? _conversationId;
    private string? _conversationKey;

    /// <summary>Identifies the retained lesson without exposing it to the media page.</summary>
    internal Guid? ConversationId => _conversationId;
    private bool _monitoringActivity;

    /// <summary>Gets whether this configuration has a previously retained voice conversation.</summary>
    public bool CanResume => _conversationId is not null;

    /// <summary>Gets the current agent name.</summary>
    public string AgentName => agentSelection.Current;

    /// <summary>Loads only the last opaque reference; voice transcripts are never persisted on the device.</summary>
    public void RestoreConversation()
    {
        _conversationKey = agentSelection.ConversationKey;
        _conversationId = Guid.TryParse(Preferences.Default.Get(_conversationKey, string.Empty), out var id) ? id : null;
    }

    /// <summary>Completes interactive sign-in before media starts, since the system browser backgrounds the app.</summary>
    /// <param name="cancellationToken">Cancels sign-in.</param>
    public async Task PrepareAsync(CancellationToken cancellationToken) =>
        _ = await tokenProviderFactory().GetAccessTokenAsync(cancellationToken);

    /// <summary>
    /// Starts a call from the web view's SDP offer and returns the SDP answer, or <see langword="null"/> when the
    /// agent offers no realtime calls.
    /// </summary>
    /// <param name="sdpOffer">The WebRTC SDP offer.</param>
    /// <param name="cancellationToken">Cancels call setup.</param>
    /// <param name="resume">Resumes the last retained voice conversation instead of starting new context.</param>
    /// <param name="retainConversation">Opts into twenty-four-hour server-side text retention.</param>
    public async Task<string?> StartAsync(
        string sdpOffer, CancellationToken cancellationToken, bool resume, bool retainConversation)
    {
        RestoreConversation();
        if (resume && (!retainConversation || _conversationId is null))
            throw new HttpRequestException("There is no retained conversation to resume.", null, System.Net.HttpStatusCode.Conflict);
        var toolActivityEnabled = toolActivityLog.Enabled;
        _lifetime = new CancellationTokenSource();
        _controls = null;
        RealtimeCallResponse? response;
#if DEBUG
        if (_policy is not null || retainConversation)
        {
            var sent = time.GetTimestamp();
            response = await clientFactory().CreateRealtimeCallAsync(AgentName, new CreateRealtimeCallRequest
            {
                SdpOffer = sdpOffer,
                ConversationId = resume ? _conversationId : null,
                RetainConversation = retainConversation,
                RetentionLifetime = retainConversation ? RealtimeCapabilitiesResponse.NoAgeExpiry : null,
                ToolActivityEnabled = toolActivityEnabled,
                LifecycleVersion = _policy?.Version,
                PolicyRevision = _policy?.PolicyRevision,
            }, cancellationToken);
            _callId = response?.CallId;
            if (_policy is { } policy)
            {
                if (response?.LifecycleVersion != policy.Version || response.LimitReason != policy.LimitReason
                    || response.ServerNowUtc is not { } server || response.DeadlineUtc is not { } deadline
                    || deadline - server > TimeSpan.FromSeconds(policy.MaximumSeconds)
                    || deadline - server + time.GetElapsedTime(sent) < TimeSpan.FromSeconds(policy.MaximumSeconds - 1))
                    throw new HttpRequestException("The call limit changed.", null, System.Net.HttpStatusCode.Conflict);
                Clock.Anchor(Clock.Generation, sent, deadline - server);
                _controls = new(time);
                if (Clock.DeadlineDue)
                    throw new HttpRequestException("Insufficient call time.", null, System.Net.HttpStatusCode.Conflict);
            }
        }
        else
#endif
        {
            response = await clientFactory().CreateRealtimeCallAsync(
                AgentName, sdpOffer, cancellationToken, resume ? _conversationId : null,
                retainConversation || resume, toolActivityEnabled);
        }
        _callId = response?.CallId;
        DefinitionVersion = response?.DefinitionVersion;
        if (response is not null)
        {
            if (toolActivityEnabled)
            {
                toolActivityLog.Begin();
                if (response.ToolActivityEnabled)
                {
                    var callId = response.CallId;
                    _monitoringActivity = true;
                    toolActivityMonitor.Start(
                        token => clientFactory().GetRealtimeToolActivityAsync(AgentName, callId, token));
                }
                else
                    toolActivityLog.SetStatus("This runtime did not enable tool activity. Update the runtime before retrying.");
            }
            _conversationId = response.ConversationId;
            if (_conversationId is { } id)
                Preferences.Default.Set(_conversationKey!, id.ToString("D"));
            else
                Preferences.Default.Remove(_conversationKey!);
        }
        return response?.SdpAnswer;
    }

    /// <summary>
    /// Ends the active call, if any, so the runtime hangs up and releases its tool connections, and returns why it
    /// ended and what it used; <see langword="null"/> when there was no call or the runtime no longer knows it.
    /// </summary>
    /// <param name="cancellationToken">Cancels the hang-up request.</param>
    /// <param name="inactivity">Whether the local quiet period expired.</param>
    /// <param name="connectionLost">Whether media failed independently of learner End.</param>
    public async Task<RealtimeCallSummaryResponse?> EndAsync(
        CancellationToken cancellationToken, bool inactivity = false, bool connectionLost = false)
    {
        var negotiated = Negotiated;
        var deadlineDue = Clock.Remaining <= TimeSpan.Zero;
        Clock.Stop();
        Audio.Stop();
        _controls = null;
        _lifetime?.Cancel();
        _lifetime?.Dispose();
        _lifetime = null;
        if (Interlocked.Exchange(ref _callId, null) is not { } callId)
            return null;
        var monitoringActivity = _monitoringActivity;
        _monitoringActivity = false;
        var ending = HangUpAsync(callId, negotiated, inactivity, deadlineDue || connectionLost, monitoringActivity, cancellationToken);
        return await toolActivityMonitor.EndAsync(() => ending);
    }

    private async Task<RealtimeCallSummaryResponse?> HangUpAsync(
        string callId, bool negotiated, bool inactivity, bool readOnly, bool monitoringActivity, CancellationToken cancellationToken)
    {
        using var deadline = new CancellationTokenSource(EndTimeout, time);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        try
        {
            var client = clientFactory();
            RealtimeCallSummaryResponse? summary;
#if DEBUG
            if (negotiated)
            {
                summary = await LessonControls.SettleAsync(time, readOnly,
                    () => inactivity
                        ? client.EndInactiveRealtimeCallAsync(AgentName, callId, timeout.Token)
                        : client.EndRealtimeCallAsync(AgentName, callId, timeout.Token),
                    () => client.GetRealtimeSummaryAsync(AgentName, callId, timeout.Token), timeout.Token);
            }
            else
#endif
            {
                summary = await client.EndRealtimeCallAsync(AgentName, callId, timeout.Token);
            }
            if (monitoringActivity)
            {
                try
                {
                    await toolActivityMonitor.ReadAsync(
                        token => client.GetRealtimeToolActivityAsync(AgentName, callId, token), timeout.Token);
                }
                catch (OperationCanceledException) when (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
                {
                    toolActivityLog.SetStatus("Final tool activity timed out. Activity may be incomplete.");
                }
            }
            return summary;
        }
        catch (Exception ex) when (ex is HttpRequestException or Microsoft.Identity.Client.MsalException
            or System.Text.Json.JsonException or InvalidDataException)
        {
            if (monitoringActivity)
                toolActivityLog.SetStatus("Call hang-up could not be confirmed. Tool activity may be incomplete.");
            // The runtime still hangs up when the call reaches its maximum duration or loses control.
            if (logger.IsEnabled(LogLevel.Warning))
                logger.LogWarning(ex, "{ClassName} could not end the realtime call", nameof(TutorCallService));
            return null;
        }
        catch (OperationCanceledException ex) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            if (monitoringActivity)
                toolActivityLog.SetStatus("Call hang-up timed out. Tool activity may be incomplete.");
            if (logger.IsEnabled(LogLevel.Warning))
                logger.LogWarning(ex, "{ClassName} timed out ending the realtime call", nameof(TutorCallService));
            return null;
        }
    }
}
