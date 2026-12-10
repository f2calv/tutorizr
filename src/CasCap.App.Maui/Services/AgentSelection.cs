using System.Security.Cryptography;
using System.Text;

namespace CasCap.Services;

/// <summary>Coordinates the selected agent with all calls in this application process.</summary>
/// <param name="read">Reads the selection for the current connection profile.</param>
/// <param name="write">Persists a selection for the current connection profile.</param>
/// <param name="conversationKey">Calculates the retained-conversation key for an agent.</param>
public sealed class AgentSelection(Func<string> read, Action<string> write, Func<string, string> conversationKey)
{
    private readonly Lock _gate = new();
    private int _activeCalls;

    /// <summary>Gets the selected agent for the current profile.</summary>
    public string Current
    {
        get
        {
            lock (_gate)
                return read();
        }
    }

    /// <summary>Gets the retained-conversation key for the selected agent and connection profile.</summary>
    public string ConversationKey
    {
        get
        {
            lock (_gate)
                return conversationKey(read());
        }
    }

    /// <summary>Changes the selection only when no call is starting, active or ending.</summary>
    public bool TrySelect(string agentName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentName);
        return TryUpdate(() => write(agentName));
    }

    /// <summary>Updates the connection preferences only when no call is using them.</summary>
    public bool TryUpdate(Action update)
    {
        ArgumentNullException.ThrowIfNull(update);
        lock (_gate)
        {
            if (_activeCalls != 0)
                return false;
            update();
            return true;
        }
    }

    /// <summary>Calculates the selection key without persisting the connection values.</summary>
    public static string SelectionKey(Uri address, string tenantId, string clientId, string agentName) =>
        "selected-agent-" + ProfileHash(address, tenantId, clientId, agentName);

    /// <summary>Calculates the retained-conversation key for an agent and profile.</summary>
    public static string RetainedConversationKey(Uri address, string tenantId, string clientId, string agentName) =>
        "voice-conversation-" + ProfileHash(address, tenantId, clientId, agentName);

    private static string ProfileHash(Uri address, string tenantId, string clientId, string agentName) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{address}|{tenantId}|{clientId}|{agentName}")));

    /// <summary>Prevents selection changes until the corresponding call ends.</summary>
    public void BeginCall()
    {
        lock (_gate)
            _activeCalls++;
    }

    /// <summary>Releases one completed call's selection lock.</summary>
    public void EndCall()
    {
        lock (_gate)
        {
            if (_activeCalls == 0)
                throw new InvalidOperationException("No call is using the agent selection.");
            _activeCalls--;
        }
    }
}
