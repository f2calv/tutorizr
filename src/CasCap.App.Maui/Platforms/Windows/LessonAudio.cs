using Windows.Media.Devices;

namespace CasCap.Services;

/// <summary>Requires confirmation before using a changed Windows audio output.</summary>
internal sealed class LessonAudio : ILessonAudio
{
    private Action? _lost;

    public void Start(Action lost)
    {
        Stop();
        _lost = lost;
        MediaDevice.DefaultAudioRenderDeviceChanged += Changed;
    }

    private void Changed(object sender, DefaultAudioRenderDeviceChangedEventArgs args) => _lost?.Invoke();

    public void Stop()
    {
        MediaDevice.DefaultAudioRenderDeviceChanged -= Changed;
        _lost = null;
    }
}
