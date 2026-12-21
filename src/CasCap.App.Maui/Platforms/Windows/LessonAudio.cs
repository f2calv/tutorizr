using Windows.Media.Devices;
using Windows.Media.SpeechSynthesis;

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

    /// <inheritdoc/>
    public async Task PromptAsync(HybridWebView callView, int generation, CancellationToken cancellationToken)
    {
        // Render with the call, not a separate native player outside WebRTC's echo reference.
        using var synthesizer = new SpeechSynthesizer();
        using var speech = await synthesizer.SynthesizeTextToStreamAsync("Still there?").AsTask(cancellationToken);
        using var stream = speech.AsStreamForRead();
        var wav = new byte[checked((int)speech.Size)];
        await stream.ReadExactlyAsync(wav, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var playback = callView.InvokeJavaScriptAsync("playQuietPrompt", CallPageJsonContext.Default.Boolean,
            [Convert.ToBase64String(wav), generation], [CallPageJsonContext.Default.String, CallPageJsonContext.Default.Int32]);
        try
        {
            if (!await playback.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken))
                throw new InvalidOperationException("The call could not play the quiet prompt.");
        }
        finally
        {
            if (!playback.IsCompleted)
                await callView.InvokeJavaScriptAsync("stopQuietPrompt", CallPageJsonContext.Default.Boolean,
                    [generation], [CallPageJsonContext.Default.Int32]).WaitAsync(TimeSpan.FromSeconds(2));
        }
    }

    public void Stop()
    {
        MediaDevice.DefaultAudioRenderDeviceChanged -= Changed;
        _lost = null;
    }
}
