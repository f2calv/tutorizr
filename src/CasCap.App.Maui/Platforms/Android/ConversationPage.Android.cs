using Android.App;
using Android.Webkit;
using Microsoft.Maui.ApplicationModel;

namespace CasCap.Pages;

public sealed partial class ConversationPage
{
    partial void CheckDeviceLocked(ref bool locked)
    {
        if (Android.App.Application.Context.GetSystemService(Android.Content.Context.KeyguardService)
            is not KeyguardManager keyguard)
            throw new InvalidOperationException("Android device lock status is unavailable.");
        locked = keyguard.IsKeyguardLocked;
    }

    partial void AllowMicrophone(WebViewInitializedEventArgs e)
    {
        if (e.PlatformArgs?.Sender is not { } webView)
            return;
        // Tutor audio starts when the call connects, after a native button tap the web view never sees.
        webView.Settings.MediaPlaybackRequiresUserGesture = false;
        webView.SetWebChromeClient(new MicrophoneChromeClient());
    }

    private partial async Task<bool> StartBackgroundCallAsync(CancellationToken cancellationToken)
    {
        if (await Permissions.RequestAsync<Permissions.Microphone>() != PermissionStatus.Granted)
            throw new UnauthorizedAccessException("Microphone permission was denied.");
        if (await Permissions.RequestAsync<Permissions.PostNotifications>() != PermissionStatus.Granted
            || !LessonForegroundService.NotificationsAvailable())
        {
            await DisplayAlertAsync("Background lesson unavailable",
                "Enable notifications to use a lesson while the screen is locked. This call will end when the device locks.",
                "OK");
            return false;
        }
        cancellationToken.ThrowIfCancellationRequested();
        var generation = CallGeneration;
        await LessonForegroundService.StartAsync(action =>
        {
            if (generation == CallGeneration)
                OnBackgroundCallAction(action);
        }, cancellationToken);
        return true;
    }

    partial void StopBackgroundCall() => LessonForegroundService.Stop();

    partial void UpdateBackgroundCallMute(bool muted) => LessonForegroundService.SetMuted(muted, _callService.PendingMute);

    private async void OnBackgroundCallAction(string action)
    {
        if (action == LessonForegroundService.MuteAction)
            await ToggleMuteAsync();
        else if (action is LessonForegroundService.EndAction or LessonForegroundService.StoppedAction)
            await EndCallAsync();
    }

    // The call page is local app content; it may use the microphone and nothing else that needs permission.
    private sealed class MicrophoneChromeClient : WebChromeClient
    {
        public override void OnPermissionRequest(PermissionRequest? request)
        {
            if (request is null)
                return;
            if (request.GetResources()?.Contains(PermissionRequest.ResourceAudioCapture) is not true)
            {
                request.Deny();
                return;
            }
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                if (await Permissions.RequestAsync<Permissions.Microphone>() == PermissionStatus.Granted)
                    request.Grant([PermissionRequest.ResourceAudioCapture]);
                else
                    request.Deny();
            });
        }
    }
}
