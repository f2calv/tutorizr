namespace CasCap.Tests.Unit;

/// <summary>Checks the bounded transcript and learner visibility independently of the MAUI UI.</summary>
[Trait("Category", "Transcript")]
public sealed class TranscriptHistoryTests
{
    [Fact]
    public void LearnerMessages_AreHiddenUntilShownAndCanBeHiddenAgain()
    {
        var history = new TranscriptHistory();
        var learner = Message("learner", learner: true);
        var tutor = Message("tutor", learner: false);
        history.Add(learner);
        history.Add(tutor);
        Assert.Equal([tutor], history.Visible);

        history.ShowLearner = true;
        Assert.Equal([learner, tutor], history.Visible);

        history.ShowLearner = false;
        Assert.Equal([tutor], history.Visible);
    }

    [Fact]
    public void Capacity_IncludesHiddenMessagesAndEvictsOldestVisibleOrHidden()
    {
        var history = new TranscriptHistory();
        history.Add(Message("old tutor", learner: false));
        history.Add(Message("old learner", learner: true));
        for (var index = 0; index < 40; index++)
            history.Add(Message(index.ToString(), learner: index % 2 == 0));

        Assert.Equal(20, history.Visible.Count);
        history.ShowLearner = true;
        Assert.Equal(40, history.Visible.Count);
        Assert.Equal("0", history.Visible[0].Text);
        Assert.Equal("39", history.Visible[^1].Text);
    }

    [Fact]
    public void Clear_RemovesHiddenMessagesAsWellAsVisibleMessages()
    {
        var history = new TranscriptHistory();
        history.Add(Message("learner", learner: true));
        Assert.True(history.HasMessages);
        Assert.Empty(history.Visible);

        history.Clear();
        history.ShowLearner = true;
        Assert.False(history.HasMessages);
        Assert.Empty(history.Visible);
    }

    private static TranscriptMessage Message(string text, bool learner) => new()
    {
        Speaker = learner ? "You" : "Tutor",
        Text = text,
        Timestamp = DateTimeOffset.UnixEpoch,
        IsLearner = learner,
    };
}
