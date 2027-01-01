using CasCap.AgentRuntime.Client.Abstractions;
using CasCap.AgentRuntime.Contracts.V1;
using Microsoft.Identity.Client;
using Microsoft.Maui.Accessibility;
using Microsoft.Maui.Storage;
using System.Net;
using System.Text.Json;

namespace CasCap.Pages;

/// <summary>Edits voice preferences and, on Android, the tutor connection settings.</summary>
public sealed partial class SettingsPage : ContentPage
{
    /// <summary>Preference keys, named after the configuration keys they supply.</summary>
    public static readonly IReadOnlyList<string> Keys = new[]
    {
        TenantIdKey, ClientIdKey, ApiScopeKey, AgentNameKey, BaseAddressKey,
    };

    private const string TenantIdKey = "TutorClientConfig:TenantId";
    private const string ClientIdKey = "TutorClientConfig:ClientId";
    private const string ApiScopeKey = "TutorClientConfig:ApiScope";
    private const string AgentNameKey = "TutorClientConfig:AgentName";
    private const string BaseAddressKey = "CasCap:AgentRuntimeClientOptions:BaseAddress";

    private readonly IPreferences _preferences;
    private readonly PreferencesConfigurationProvider? _settings;
    private readonly VoiceCallPreferences _voicePreferences;
    private readonly Func<VoiceCapabilityClient> _capabilityClientFactory;
    private readonly Func<IAgentRuntimeClient> _runtimeClientFactory;
    private readonly AgentSelection _agentSelection;
    private IReadOnlyList<AgentDiscoveryResponse> _agents = [];

    /// <summary>Initializes a new instance of the <see cref="SettingsPage"/> class.</summary>
    /// <param name="preferences">The device preference store.</param>
    /// <param name="voicePreferences">The saved voice preferences.</param>
    /// <param name="capabilityClientFactory">Creates the runtime client when the user requests a check.</param>
    /// <param name="runtimeClientFactory">Creates the authenticated runtime client on demand.</param>
    /// <param name="agentSelection">Coordinates the selected agent and active calls.</param>
    /// <param name="settings">The configuration provider, when the platform supports editing connection settings.</param>
    public SettingsPage(
        IPreferences preferences,
        VoiceCallPreferences voicePreferences,
        Func<VoiceCapabilityClient> capabilityClientFactory,
        Func<IAgentRuntimeClient> runtimeClientFactory,
        AgentSelection agentSelection,
        PreferencesConfigurationProvider? settings = null)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(voicePreferences);
        ArgumentNullException.ThrowIfNull(capabilityClientFactory);

        InitializeComponent();
        _preferences = preferences;
        _settings = settings;
        _voicePreferences = voicePreferences;
        _capabilityClientFactory = capabilityClientFactory;
        _runtimeClientFactory = runtimeClientFactory;
        _agentSelection = agentSelection;
        ConnectionSettings.IsVisible = settings is not null;
        WindowsSettingsHint.IsVisible = settings is null;
    }

    /// <inheritdoc/>
    protected override void OnAppearing()
    {
        base.OnAppearing();
        RememberConversationSwitch.IsToggled = _voicePreferences.RetainNewCalls;
        try
        {
            SelectedAgentLabel.Text = $"Current agent: {_agentSelection.Current}";
        }
        catch (OptionsValidationException)
        {
            SelectedAgentLabel.Text = "Enter the connection settings to select an agent.";
        }
        if (_settings is null)
            return;

        TenantIdEntry.Text = _preferences.Get(TenantIdKey, string.Empty);
        ClientIdEntry.Text = _preferences.Get(ClientIdKey, string.Empty);
        ApiScopeEntry.Text = _preferences.Get(ApiScopeKey, string.Empty);
        AgentNameEntry.Text = _preferences.Get(AgentNameKey, string.Empty);
        BaseAddressEntry.Text = _preferences.Get(BaseAddressKey, string.Empty);
    }

    private void OnRetentionToggled(object? sender, ToggledEventArgs e) =>
        _voicePreferences.RetainNewCalls = e.Value;

    private async void OnLoadAgentsClicked(object? sender, EventArgs e)
    {
        LoadAgentsButton.IsEnabled = false;
        SelectAgentButton.IsEnabled = false;
        AgentsPicker.Items.Clear();
        _agents = [];
        ShowAgentStatus("Loading available agents...");
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        try
        {
            var client = _runtimeClientFactory();
            _agents = await AgentDiscovery.GetAllAsync(client.GetAgentsAsync, timeout.Token);
            foreach (var agent in _agents)
                AgentsPicker.Items.Add($"{agent.DisplayName} ({agent.AgentName}) — voice: {(agent.VoiceEnabled ? "yes" : "no")}, text: {(agent.TextEnabled ? "yes" : "no")}");
            ShowAgentStatus(_agents.Count == 0
                ? "No discoverable agents are available. Manual configuration remains available."
                : "Choose an agent. Discovery does not guarantee provider availability.");
        }
        catch (OptionsValidationException)
        {
            ShowAgentStatus("Tutor connection settings are incomplete.", isError: true);
        }
        catch (MsalException ex)
        {
            ShowAgentStatus($"Sign-in failed or was cancelled ({ex.ErrorCode}).", isError: true);
        }
        catch (OperationCanceledException)
        {
            ShowAgentStatus("Agent discovery timed out or was cancelled.", isError: true);
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            ShowAgentStatus("Your account is not allowed to discover agents.", isError: true);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            ShowAgentStatus("Agent discovery returned HTTP 404. Check the runtime address and path, "
                + "and whether discovery is exposed by the runtime. Manual configuration remains available.", isError: true);
        }
        catch (HttpRequestException ex)
        {
            ShowAgentStatus($"Could not read available agents. {RuntimeFailure.Describe(ex)}", isError: true);
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException)
        {
            ShowAgentStatus("The runtime returned invalid agent information.", isError: true);
        }
        finally
        {
            LoadAgentsButton.IsEnabled = true;
        }
        SemanticScreenReader.Default.Announce(AgentStatusLabel.Text);
    }

    private void OnAgentChanged(object? sender, EventArgs e)
    {
        var index = AgentsPicker.SelectedIndex;
        SelectAgentButton.IsEnabled = index >= 0 && index < _agents.Count;
        AgentDescriptionLabel.Text = SelectAgentButton.IsEnabled ? _agents[index].Description : string.Empty;
    }

    private void OnSelectAgentClicked(object? sender, EventArgs e)
    {
        var index = AgentsPicker.SelectedIndex;
        if (index < 0 || index >= _agents.Count)
            return;
        var agent = _agents[index];
        if (!_agentSelection.TrySelect(agent.AgentName))
        {
            ShowAgentStatus("End the active call before changing the agent.", isError: true);
            SemanticScreenReader.Default.Announce(AgentStatusLabel.Text);
            return;
        }
        SelectedAgentLabel.Text = $"Current agent: {agent.AgentName}";
        CapabilityStatusLabel.Text = "Not checked for the selected agent.";
        ShowAgentStatus(agent.VoiceEnabled
            ? "Agent selected. The next call will use it."
            : "Agent selected, but voice is not available to this account.");
        SemanticScreenReader.Default.Announce(AgentStatusLabel.Text);
    }

    private async void OnCheckCapabilitiesClicked(object? sender, EventArgs e)
    {
        CheckCapabilitiesButton.IsEnabled = false;
        SaveSettingsButton.IsEnabled = false;
        CapabilityStatusLabel.Text = "Checking tutor capabilities…";
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        try
        {
            CapabilityStatusLabel.Text = await ReadCapabilitiesAsync(timeout.Token);
        }
        finally
        {
            CheckCapabilitiesButton.IsEnabled = true;
            SaveSettingsButton.IsEnabled = true;
        }
        SemanticScreenReader.Default.Announce(CapabilityStatusLabel.Text);
    }

    private async Task<string> ReadCapabilitiesAsync(CancellationToken cancellationToken)
    {
        try
        {
            var capabilities = await _capabilityClientFactory().GetAsync(cancellationToken);
            return capabilities is null
                ? "The capability endpoint returned HTTP 404. Check the saved tutor name and runtime address, "
                    + "including any path prefix. The runtime may not support this check. "
                    + "If you changed settings after connecting, reopen the app first."
                : $"Voice: {(capabilities.VoiceEnabled ? "configured" : "not configured")}\n"
                    + $"Knowledge tools for voice: {(capabilities.KnowledgeToolsEnabled ? "enabled" : "disabled")}\n"
                    + $"Retention policy: {(capabilities.RetentionAllowed ? "allowed by the runtime configuration" : "not allowed")}\n"
                    + "This does not check provider health, document availability, your permissions, or an existing conversation.";
        }
        catch (OptionsValidationException)
        {
            return "Tutor connection settings are incomplete.";
        }
        catch (MsalException ex)
        {
            return $"Sign-in failed or was cancelled ({ex.ErrorCode}). Tutor capabilities are unknown.";
        }
        catch (OperationCanceledException)
        {
            return "The capability check timed out or was cancelled.";
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return "Your account is not allowed to check this tutor's voice capabilities.";
        }
        catch (HttpRequestException ex)
        {
            return $"Could not read tutor capabilities. {RuntimeFailure.Describe(ex)}";
        }
        catch (JsonException)
        {
            return "The runtime did not return valid capability information.";
        }
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        if (_settings is null)
            return;

        var values = new Dictionary<string, string>
        {
            [TenantIdKey] = (TenantIdEntry.Text ?? string.Empty).Trim(),
            [ClientIdKey] = (ClientIdEntry.Text ?? string.Empty).Trim(),
            [ApiScopeKey] = (ApiScopeEntry.Text ?? string.Empty).Trim(),
            [AgentNameKey] = (AgentNameEntry.Text ?? string.Empty).Trim(),
            [BaseAddressKey] = (BaseAddressEntry.Text ?? string.Empty).Trim(),
        };
        var errors = new List<string>();
        if (!Guid.TryParse(values[TenantIdKey], out _))
            errors.Add("The directory ID must be a GUID.");
        if (!Guid.TryParse(values[ClientIdKey], out _))
            errors.Add("The application ID must be a GUID.");
        if (values[ApiScopeKey].Length == 0 || values[AgentNameKey].Length == 0)
            errors.Add("Enter the runtime API scopes and the tutor agent name.");
        if (!Uri.TryCreate(values[BaseAddressKey], UriKind.Absolute, out var address) || address.Scheme != Uri.UriSchemeHttps)
            errors.Add("The runtime address must be an https:// URL.");
        if (errors.Count > 0)
        {
            ShowStatus(string.Join(" ", errors));
            await DisplayAlertAsync("Settings not saved", string.Join(Environment.NewLine, errors), "OK");
            return;
        }

        if (!_agentSelection.TryUpdate(() =>
        {
            foreach (var (key, value) in values)
                _preferences.Set(key, value);
            var selectionKey = AgentSelection.SelectionKey(address!, values[TenantIdKey], values[ClientIdKey], values[AgentNameKey]);
            _preferences.Set(selectionKey, values[AgentNameKey]);
        }))
        {
            ShowStatus("End the active call before changing connection settings.");
            return;
        }
        _settings.Reload();
        CapabilityStatusLabel.Text = "Not checked. Reopen the app before checking if you already connected to the runtime.";
        // Sign-in and runtime settings may already have been read by a capability check or call.
        const string saved = "If you already checked capabilities or started a call, reopen the app to use the new settings.";
        ShowStatus($"Saved. {saved}");
        await DisplayAlertAsync("Settings saved", saved, "OK");
    }

    private void ShowStatus(string text)
    {
        StatusLabel.Text = text;
        SemanticScreenReader.Default.Announce(text);
    }

    private void ShowAgentStatus(string text, bool isError = false)
    {
        AgentStatusLabel.Text = isError ? $"Error: {text}" : text;
        if (isError)
            AgentStatusLabel.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#B3261E"), Color.FromArgb("#F2B8B5"));
        else
            AgentStatusLabel.ClearValue(Label.TextColorProperty);
    }
}
