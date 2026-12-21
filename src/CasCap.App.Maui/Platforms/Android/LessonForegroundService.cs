using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics.Drawables;
using Android.Media;
using Android.Media.Session;
using Android.OS;

namespace CasCap;

/// <summary>Marks an active, user-initiated lesson as foreground work and exposes its controls.</summary>
[Service(Exported = false, ForegroundServiceType = ForegroundService.TypeMicrophone | ForegroundService.TypeMediaPlayback)]
public sealed class LessonForegroundService : Service
{
    private const string ChannelId = "lesson";
    private const int NotificationId = 1001;
    private const string StartAction = "start";
    internal const string MuteAction = "mute";
    internal const string EndAction = "end";
    internal const string StoppedAction = "stopped";
    private static TaskCompletionSource<bool>? _started;
    private static Action<string>? _action;
    private static int _generation;
    private static LessonForegroundService? _instance;
    private MediaSession? _mediaSession;
    private LessonMediaSessionCallback? _mediaCallback;
    private bool _muted;
    private bool _retry;
    private bool _microphoneOpen;

    internal static bool NotificationsAvailable()
    {
        var manager = (NotificationManager)(Android.App.Application.Context.GetSystemService(NotificationService)
            ?? throw new InvalidOperationException("Android notification service is unavailable."));
        return manager.AreNotificationsEnabled()
            && manager.GetNotificationChannel(ChannelId)?.Importance != NotificationImportance.None;
    }

    internal static async Task StartAsync(Action<string> action, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_started is not null || _instance is not null)
            throw new InvalidOperationException("A background lesson is already active.");
        _generation++;
        _action = action;
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _started = started;
        try
        {
            var context = Android.App.Application.Context;
            using var intent = new Intent(context, typeof(LessonForegroundService));
            intent.SetAction(StartAction);
            context.StartForegroundService(intent);
            await started.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
        }
        catch (Exception ex) when (ex is Java.Lang.SecurityException or Java.Lang.IllegalStateException)
        {
            Stop();
            throw new InvalidOperationException("Android refused to start the background lesson.", ex);
        }
        catch (Exception ex) when (ex is TimeoutException or System.OperationCanceledException or InvalidOperationException)
        {
            Stop();
            throw;
        }
    }

    internal static void Stop()
    {
        _action = null;
        _started = null;
        _instance = null;
        var context = Android.App.Application.Context;
        using var intent = new Intent(context, typeof(LessonForegroundService));
        context.StopService(intent);
    }

    internal static void SetMuted(bool muted, bool retry)
    {
        if (_instance is not { } service)
            return;
        if (service._microphoneOpen && service._muted == muted && service._retry == retry)
            return;
        service._retry = retry;
        service._muted = muted;
        service._microphoneOpen = true;
        service.UpdateMediaSession();
        service.GetNotificationManager().Notify(NotificationId, service.BuildNotification());
    }

    /// <inheritdoc/>
    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        if (intent?.Action == StartAction && _started is { } started)
        {
            try
            {
                var channel = new NotificationChannel(ChannelId, "Live lessons", NotificationImportance.Low);
                GetNotificationManager().CreateNotificationChannel(channel);
                _mediaSession = new MediaSession(this, "Tutorizr lesson");
                _mediaCallback = new LessonMediaSessionCallback(this);
                _mediaSession.SetCallback(_mediaCallback);
                _mediaSession.SetSessionActivity(CreateOpenIntent());
                UpdateMediaSession();
                _mediaSession.Active = true;
                var types = ForegroundService.TypeMediaPlayback;
                if (OperatingSystem.IsAndroidVersionAtLeast(30))
                    types |= ForegroundService.TypeMicrophone;
                StartForeground(NotificationId, BuildNotification(), types);
                CompleteStart(this, started);
            }
            catch (Exception ex) when (ex is Java.Lang.SecurityException or Java.Lang.IllegalStateException
                or InvalidOperationException)
            {
                started.TrySetException(new InvalidOperationException("Android refused the background lesson.", ex));
                StopSelf();
            }
        }
        else if (intent?.Action is MuteAction or EndAction && _action is { } action)
        {
            if (intent.GetIntExtra("generation", -1) == _generation && (intent.Action != MuteAction || _microphoneOpen))
                action(intent.Action);
        }
        else
        {
            StopSelf();
        }
        return StartCommandResult.NotSticky;
    }

    /// <inheritdoc/>
    public override void OnDestroy()
    {
        if (_mediaSession is { } session)
        {
            session.Active = false;
            session.Release();
            session.Dispose();
            _mediaSession = null;
        }
        _mediaCallback?.Dispose();
        _mediaCallback = null;
        ReleaseService(this);
        base.OnDestroy();
    }

    private static void CompleteStart(LessonForegroundService service, TaskCompletionSource<bool> started)
    {
        _instance = service;
        started.TrySetResult(true);
    }

    private static void ReleaseService(LessonForegroundService service)
    {
        if (_instance != service)
            return;
        _instance = null;
        _started = null;
        var action = _action;
        _action = null;
        action?.Invoke(StoppedAction);
    }

    /// <inheritdoc/>
    public override IBinder? OnBind(Intent? intent) => null;

    private NotificationManager GetNotificationManager() =>
        (NotificationManager)(GetSystemService(NotificationService)
            ?? throw new InvalidOperationException("Android notification service is unavailable."));

    private void UpdateMediaSession()
    {
        if (_mediaSession is not { } session)
            return;

        using var metadataBuilder = new MediaMetadata.Builder();
        metadataBuilder.PutString(MediaMetadata.MetadataKeyTitle, "Language lesson in progress");
        metadataBuilder.PutString(MediaMetadata.MetadataKeyArtist,
            !_microphoneOpen ? "Connecting" : _muted ? "Microphone muted" : "Microphone enabled");
        using var metadata = metadataBuilder.Build();
        session.SetMetadata(metadata);

        using var state = new PlaybackState.Builder();
        state.SetState(_microphoneOpen ? PlaybackStateCode.Playing : PlaybackStateCode.Connecting, -1, 0);
        state.SetActions(0);
        if (_microphoneOpen)
            state.AddCustomAction(MuteAction, _retry ? "Retry mute" : _muted ? "Unmute microphone" : "Mute microphone",
                _muted ? Resource.Drawable.lesson_mic_off : Resource.Drawable.lesson_mic);
        state.AddCustomAction(EndAction, "End lesson", Resource.Drawable.lesson_end);
        using var playbackState = state.Build();
        session.SetPlaybackState(playbackState);
    }

    private PendingIntent? CreateOpenIntent()
    {
        using var openIntent = new Intent(this, typeof(MainActivity));
        openIntent.AddFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        return PendingIntent.GetActivity(this, 3, openIntent, PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);
    }

    private Notification BuildNotification()
    {
        using var muteIntent = new Intent(this, typeof(LessonForegroundService));
        muteIntent.SetAction(MuteAction);
        muteIntent.PutExtra("generation", _generation);
        using var endIntent = new Intent(this, typeof(LessonForegroundService));
        endIntent.SetAction(EndAction);
        endIntent.PutExtra("generation", _generation);
        var flags = PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable;
        var mute = PendingIntent.GetService(this, _generation, muteIntent, flags);
        var end = PendingIntent.GetService(this, _generation, endIntent, flags);
        using var style = new Notification.MediaStyle();
        style.SetMediaSession(_mediaSession?.SessionToken);
        style.SetShowActionsInCompactView(_microphoneOpen ? [0, 1] : [0]);
        using var builder = new Notification.Builder(this, ChannelId);
        builder.SetSmallIcon(Android.Resource.Drawable.IcDialogInfo)
            .SetContentTitle("Language lesson in progress")
            .SetContentText(!_microphoneOpen ? "Connecting" : _muted ? "Microphone muted" : "Microphone enabled")
            .SetContentIntent(CreateOpenIntent())
            .SetVisibility(NotificationVisibility.Public)
            .SetStyle(style)
            .SetOngoing(true);
        if (_microphoneOpen)
            builder.AddAction(new Notification.Action.Builder(
                Icon.CreateWithResource(this, _muted ? Resource.Drawable.lesson_mic_off : Resource.Drawable.lesson_mic),
                _retry ? "Retry mute" : _muted ? "Unmute" : "Mute", mute).Build());
        return builder.AddAction(new Notification.Action.Builder(
            Icon.CreateWithResource(this, Resource.Drawable.lesson_end), "End", end).Build()).Build();
    }

    private sealed class LessonMediaSessionCallback(LessonForegroundService service) : MediaSession.Callback
    {
        public override void OnCustomAction(string? action, Bundle? extras)
        {
            if (_instance == service && (action is EndAction || action is MuteAction && service._microphoneOpen))
                _action?.Invoke(action);
        }
    }
}
