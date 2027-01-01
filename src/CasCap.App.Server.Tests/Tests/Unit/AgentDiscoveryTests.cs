using CasCap.AgentRuntime.Contracts.V1;
using System.Text.Json;

namespace CasCap.Tests.Unit;

/// <summary>Checks discovery pagination, failure descriptions and the call-safe selection state.</summary>
[Trait("Category", "Routing")]
public sealed class AgentDiscoveryTests
{
    [Fact]
    public async Task GetAllAsync_ContinuesPastEmptyPages()
    {
        var offsets = new List<int>();
        Task<AgentDiscoveryPageResponse> Page(int offset, CancellationToken token)
        {
            offsets.Add(offset);
            return Task.FromResult(offset == 0
                ? new AgentDiscoveryPageResponse { Items = [], NextOffset = 100 }
                : new AgentDiscoveryPageResponse
                {
                    Items = [new AgentDiscoveryResponse
                    {
                        AgentName = "example", DisplayName = "Example", Description = "Example agent",
                        TextEnabled = true, VoiceEnabled = false,
                    }],
                });
        }

        var agents = await AgentDiscovery.GetAllAsync(Page, TestContext.Current.CancellationToken);
        Assert.Equal([0, 100], offsets);
        var agent = Assert.Single(agents);
        Assert.Equal("example", agent.AgentName);
        Assert.True(agent.TextEnabled);
        Assert.False(agent.VoiceEnabled);
    }

    [Fact]
    public async Task GetAllAsync_RejectsInvalidContinuation()
    {
        Task<AgentDiscoveryPageResponse> Page(int offset, CancellationToken token) =>
            Task.FromResult(new AgentDiscoveryPageResponse { Items = [], NextOffset = offset });

        await Assert.ThrowsAsync<JsonException>(() => AgentDiscovery.GetAllAsync(Page, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GetAllAsync_PropagatesPageFailure()
    {
        Task<AgentDiscoveryPageResponse> Page(int offset, CancellationToken token) =>
            Task.FromException<AgentDiscoveryPageResponse>(new HttpRequestException("Request failed."));

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            AgentDiscovery.GetAllAsync(Page, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Describe_NamesTheStatusOrConnectionCauseWithoutMessages()
    {
        var unavailable = new HttpRequestException("private", null, System.Net.HttpStatusCode.ServiceUnavailable);
        var unreachable = new HttpRequestException(HttpRequestError.NameResolutionError, "private",
            new IOException("private", new TimeoutException("private")));

        Assert.Equal("The runtime returned HTTP 503.", RuntimeFailure.Describe(unavailable));
        var text = RuntimeFailure.Describe(unreachable);
        Assert.Contains("(NameResolutionError > IOException > TimeoutException)", text, StringComparison.Ordinal);
        Assert.DoesNotContain("private", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Selection_StaysFixedUntilEveryCallEnds()
    {
        var selected = "first";
        var selection = new AgentSelection(() => selected, value => selected = value, name => $"conversation-{name}");
        selection.BeginCall();
        selection.BeginCall();
        Assert.False(selection.TrySelect("second"));
        Assert.False(selection.TryUpdate(() => selected = "third"));
        selection.EndCall();
        Assert.False(selection.TrySelect("second"));
        Assert.Equal("first", selection.Current);
        Assert.Equal("conversation-first", selection.ConversationKey);
        selection.EndCall();
        Assert.True(selection.TrySelect("second"));
        Assert.Equal("second", selection.Current);
        Assert.Equal("conversation-second", selection.ConversationKey);
    }

    [Fact]
    public void Selection_RejectsUnbalancedRelease()
    {
        var selection = new AgentSelection(() => "first", _ => { }, name => name);
        Assert.Throws<InvalidOperationException>(selection.EndCall);
    }

    [Fact]
    public void Selection_SeparatesProfilesAndRetainedConversations()
    {
        var address = new Uri("https://runtime.example.com/");
        var first = AgentSelection.RetainedConversationKey(address, "tenant", "client", "first");
        var second = AgentSelection.RetainedConversationKey(address, "tenant", "client", "second");
        var otherProfile = AgentSelection.RetainedConversationKey(address, "tenant", "other-client", "first");
        Assert.Equal("voice-conversation-885C51E7BE0DD4F59C1C855E0B49318823406678D2CCFC63EDECF6270B6E5802", first);
        Assert.NotEqual(first, second);
        Assert.NotEqual(first, otherProfile);
        Assert.NotEqual(first, AgentSelection.SelectionKey(address, "tenant", "client", "first"));
    }
}
