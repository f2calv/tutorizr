using Microsoft.Maui.Storage;

namespace CasCap.Services;

/// <summary>Stores the retention choice for new calls on the device.</summary>
/// <param name="preferences">The device preference store.</param>
public sealed class VoiceCallPreferences(IPreferences preferences)
{
    private const string RetainNewCallsKey = "RetainNewCalls.NoAgeExpiry";

    /// <summary>Gets or sets whether to request text retention for new calls.</summary>
    public bool RetainNewCalls
    {
        get => preferences.Get(RetainNewCallsKey, false);
        set => preferences.Set(RetainNewCallsKey, value);
    }
}
