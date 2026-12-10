using System.Collections.ObjectModel;

namespace CasCap.Services;

/// <summary>Holds bounded transient messages and the subset currently visible to the learner.</summary>
public sealed class TranscriptHistory
{
    private const int Capacity = 40;
    private readonly Queue<TranscriptMessage> _messages = new();
    private readonly ObservableCollection<TranscriptMessage> _visible = [];
    private bool _showLearner;

    /// <summary>Initializes an empty transcript with learner messages hidden.</summary>
    public TranscriptHistory() => Visible = new ReadOnlyObservableCollection<TranscriptMessage>(_visible);

    /// <summary>Gets the visible messages in conversation order.</summary>
    public ReadOnlyObservableCollection<TranscriptMessage> Visible { get; }

    /// <summary>Gets whether the history contains any messages, including hidden ones.</summary>
    public bool HasMessages => _messages.Count > 0;

    /// <summary>Gets or sets whether learner messages are visible.</summary>
    public bool ShowLearner
    {
        get => _showLearner;
        set
        {
            if (_showLearner == value)
                return;
            _showLearner = value;
            _visible.Clear();
            foreach (var message in _messages.Where(IsVisible))
                _visible.Add(message);
        }
    }

    /// <summary>Adds a message, removing the oldest message when the total limit is reached.</summary>
    public void Add(TranscriptMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (_messages.Count == Capacity)
        {
            var oldest = _messages.Dequeue();
            if (IsVisible(oldest))
                _visible.RemoveAt(0);
        }
        _messages.Enqueue(message);
        if (IsVisible(message))
            _visible.Add(message);
    }

    /// <summary>Clears both visible and hidden messages.</summary>
    public void Clear()
    {
        _messages.Clear();
        _visible.Clear();
    }

    private bool IsVisible(TranscriptMessage message) => _showLearner || !message.IsLearner;
}
