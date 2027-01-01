using System.ComponentModel;

namespace CasCap.Models;

/// <summary>A transient learner or tutor utterance or local notice displayed in the current conversation.</summary>
public sealed class TranscriptMessage : INotifyPropertyChanged
{
    /// <inheritdoc/>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Creates a message from text the runtime saved, which has no time, clip or reply identity.</summary>
    /// <param name="role">The runtime's speaker role.</param>
    /// <param name="text">The saved transcript.</param>
    public static TranscriptMessage FromSaved(string role, string text)
    {
        var learner = role == "user";
        return new() { Speaker = learner ? "You" : "Tutor", Text = text, IsLearner = learner, Timestamp = null };
    }

    /// <summary>Gets the human-readable speaker label.</summary>
    public required string Speaker { get; init; }

    /// <summary>Gets the utterance text, which is never written to operational logs or local storage.</summary>
    public required string Text { get; init; }

    /// <summary>Gets the local time at which the transcript arrived, or null for text saved in an earlier call.</summary>
    public required DateTimeOffset? Timestamp { get; init; }

    /// <summary>Gets whether the utterance belongs to the learner.</summary>
    public bool IsLearner { get; init; }

    /// <summary>Gets the selected tutor item identity, independent of current playback.</summary>
    public string? ReplyId { get; init; }

    /// <summary>Gets the generation-scoped audio response identity.</summary>
    public string? ResponseId { get; init; }

    /// <summary>Gets the originating call generation.</summary>
    public int Generation { get; init; }

    /// <summary>Gets the definition revision negotiated for this message.</summary>
    public string? DefinitionVersion { get; init; }

    /// <summary>Gets whether this message has tutor actions.</summary>
    public bool IsTutor => Speaker == "Tutor";

    /// <summary>Gets whether this message can be rated without guessing its origin.</summary>
    public bool CanRate => IsTutor && !string.IsNullOrWhiteSpace(ReplyId) && !string.IsNullOrWhiteSpace(DefinitionVersion);

    /// <summary>Gets the state of the corresponding remote recording.</summary>
    public string? ReplayState
    {
        get;
        internal set
        {
            if (field == value)
                return;
            var available = CanReplay;
            field = value;
            if (available != CanReplay)
            {
                PropertyChanged?.Invoke(this, new(nameof(CanReplay)));
                PropertyChanged?.Invoke(this, new(nameof(ActionStatus)));
            }
            PropertyChanged?.Invoke(this, new(nameof(ReplayState)));
            PropertyChanged?.Invoke(this, new(nameof(ReplayLabel)));
        }
    }

    /// <summary>Gets whether retained audio is available.</summary>
    public bool CanReplay => IsTutor && ResponseId is not null && ReplayState is "ready" or "partial" or "playing";

    /// <summary>Gets the current playback action.</summary>
    public string ReplayLabel => ReplayState switch
    {
        "playing" => "Stop replay",
        "partial" => "Replay interrupted tutor clip",
        _ => "Replay tutor clip",
    };

    /// <summary>Gets the last successfully saved rating, or null if not rated.</summary>
    public bool? Helpful
    {
        get;
        internal set
        {
            if (field == value)
                return;
            field = value;
            PropertyChanged?.Invoke(this, new(nameof(Helpful)));
        }
    }

    /// <summary>Gets a short explanation of audio availability and feedback status.</summary>
    public string ActionStatus => Timestamp is null ? string.Empty : string.Join(" · ", new[]
    {
        CanReplay ? null : "No clip available",
        CanRate ? null : "Rating unavailable: missing reply ID or revision",
    }.Where(value => value is not null));
}
