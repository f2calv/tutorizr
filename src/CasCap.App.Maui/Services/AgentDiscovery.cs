using CasCap.AgentRuntime.Contracts.V1;
using System.Text.Json;

namespace CasCap.Services;

/// <summary>Collects all pages of the caller's discoverable agents.</summary>
public static class AgentDiscovery
{
    /// <summary>Reads all pages, including empty pages with a continuation.</summary>
    public static async Task<IReadOnlyList<AgentDiscoveryResponse>> GetAllAsync(
        Func<int, CancellationToken, Task<AgentDiscoveryPageResponse>> getPage,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(getPage);
        var result = new List<AgentDiscoveryResponse>();
        var offset = 0;
        while (true)
        {
            var page = await getPage(offset, cancellationToken);
            if (page.Items is null || page.Items.Any(item => item is null || string.IsNullOrWhiteSpace(item.AgentName)
                || string.IsNullOrWhiteSpace(item.DisplayName) || item.Description is null))
                throw new JsonException("Agent Runtime returned invalid agent metadata.");
            result.AddRange(page.Items);
            if (page.NextOffset is not { } next)
                return result;
            if (next <= offset)
                throw new JsonException("Agent Runtime returned an invalid discovery continuation.");
            offset = next;
        }
    }
}
