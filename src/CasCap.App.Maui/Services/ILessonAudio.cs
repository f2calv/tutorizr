namespace CasCap.Services;

/// <summary>Observes the platform playback route while WebRTC and local tones share the web view.</summary>
public interface ILessonAudio
{
    /// <summary>Starts listening for loss of the current output.</summary>
    public void Start(Action lost);

    /// <summary>Speaks a cancellable local notice without creating a tutor turn.</summary>
    public Task PromptAsync(HybridWebView callView, int generation, CancellationToken cancellationToken) =>
        Microsoft.Maui.Media.TextToSpeech.Default.SpeakAsync("Still there?", cancelToken: cancellationToken);

    /// <summary>Releases platform event handlers at teardown.</summary>
    public void Stop();
}
