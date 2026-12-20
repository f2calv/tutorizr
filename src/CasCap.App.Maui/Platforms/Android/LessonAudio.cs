using Android.Content;
using Android.Media;

namespace CasCap.Services;

/// <summary>Responds to the Android warning before external playback falls back to the speaker.</summary>
internal sealed class LessonAudio : BroadcastReceiver, ILessonAudio
{
    private Action? _lost;

    public void Start(Action lost)
    {
        Stop();
        using var filter = new IntentFilter(AudioManager.ActionAudioBecomingNoisy);
        Android.App.Application.Context.RegisterReceiver(this, filter);
        _lost = lost;
    }

    public override void OnReceive(Context? context, Intent? intent)
    {
        if (intent?.Action == AudioManager.ActionAudioBecomingNoisy)
            _lost?.Invoke();
    }

    public void Stop()
    {
        if (_lost is null)
            return;
        _lost = null;
        Android.App.Application.Context.UnregisterReceiver(this);
    }
}
