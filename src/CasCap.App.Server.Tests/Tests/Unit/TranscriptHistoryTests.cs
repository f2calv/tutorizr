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

    [Fact]
    public void ReplayAndRating_NotifyTheEarlierRowWithoutChangingTheCollection()
    {
        var history = new TranscriptHistory();
        var first = Message("first", false, "first", "1");
        var latest = Message("latest", false, "latest", "2");
        history.Add(first);
        history.Add(latest);
        var changes = new List<string?>();
        var collectionChanges = 0;
        ((System.Collections.Specialized.INotifyCollectionChanged)history.Visible).CollectionChanged += (_, _) => collectionChanges++;
        first.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        first.ReplayState = "playing";
        first.Helpful = true;
        first.ReplayState = "ready";
        first.Helpful = false;
        Assert.Equal(0, collectionChanges);
        Assert.Same(first, history.Visible[0]);
        Assert.Equal(2, changes.Count(name => name == nameof(TranscriptMessage.ReplayState)));
        Assert.Equal(2, changes.Count(name => name == nameof(TranscriptMessage.Helpful)));
        Assert.DoesNotContain(nameof(TranscriptMessage.CanReplay), changes);
        Assert.Empty(first.ActionStatus);
        Assert.False(first.Helpful);
        Assert.Null(latest.Helpful);
        first.ReplayState = "unavailable";
        Assert.False(first.CanReplay);
        Assert.Contains(nameof(TranscriptMessage.CanReplay), changes);
    }

    [Fact]
    public void Rating_TargetsEarlierReplyWithoutStoringTextAndExpiresAfterThirtyDays()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var clock = new CasCap.TestData.ManualTimeProvider(DateTimeOffset.UtcNow);
            var store = new ReplyFeedbackStore(directory.FullName, clock);
            var first = Message("not retained", false, "first", "1");
            var second = Message("not retained", false, "second", "2");
            store.Save(first, true);
            store.Save(first, false);
            var file = Assert.Single(directory.GetFiles());
            using var rating = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file.FullName));
            Assert.Equal(3, rating.RootElement.EnumerateObject().Count());
            Assert.Equal("first", rating.RootElement.GetProperty("replyId").GetString());
            Assert.Equal("1", rating.RootElement.GetProperty("definitionVersion").GetString());
            Assert.False(rating.RootElement.GetProperty("helpful").GetBoolean());
            Assert.Throws<InvalidOperationException>(() => store.Save(Message("unknown", false, "second"), true));
            file.LastWriteTimeUtc = clock.GetUtcNow().UtcDateTime;
            clock.Advance(TimeSpan.FromDays(30));
            store.Save(second, true);
            Assert.False(File.Exists(file.FullName));
            Assert.Single(directory.GetFiles());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static TranscriptMessage Message(string text, bool learner, string? replyId = null, string? version = null) => new()
    {
        Speaker = learner ? "You" : "Tutor",
        Text = text,
        Timestamp = DateTimeOffset.UnixEpoch,
        IsLearner = learner,
        ReplyId = replyId,
        ResponseId = replyId,
        ReplayState = replyId is null ? null : "ready",
        DefinitionVersion = version,
    };
}
