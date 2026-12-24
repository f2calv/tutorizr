# tutorizr

tutorizr is a language-agnostic language-learning app powered by realtime AI models through the
[Agentizr agent runtime](https://github.com/f2calv/agentizr). Its teaching behaviour, language,
model and session live in a tutor agent definition published to the runtime, rather than being
hardcoded in the application. tutorizr supplies the live voice client and learner-progress tools.

- **Admin/debug chat:** a .NET 11 host relays a Signal group's conversation, including transcribed
  voice notes, to the runtime through the [Comms pipeline](https://github.com/f2calv/signalizr/blob/1.3.2/src/CasCap.Comms.AI/README.md).
  Signal is not a learner identity and cannot access learner progress.
- **Learner progress:** the same host exposes learner-progress tools over Model Context Protocol (MCP),
  backed by per-login Redis keys, which the runtime calls during a voice lesson.
- **Live voice:** a .NET 11 MAUI client for Android and Windows holds continuous, interruptible voice calls through Agentizr's
  brokered realtime calls ([agentizr#29](https://github.com/f2calv/agentizr/pull/29)): the runtime applies
  the tutor definition and runs its tools, while audio flows over WebRTC between the client and Azure OpenAI.

The first example tutor teaches German; the application is not tied to German or any one language.
Its learner tools model language learning: CEFR levels, spaced-repetition vocabulary and categorised
mistakes. Realtime voice currently uses Azure OpenAI through Agentizr. This repository ships no
tutor definition, model, word lists or exam material.

## Projects

| Unit | Purpose | Availability |
| --- | --- | --- |
| [Application host](src/CasCap.App.Server/README.md) | Signal communications and authenticated learner MCP tools | Release uses published packages; Debug uses adjacent sources |
| [Host tests](src/CasCap.App.Server.Tests/README.md) | Offline tool, scheduling, identity, diagnostics and MCP transport checks | 47 methods, 71 source-declared cases |
| [Live voice client](src/CasCap.App.Maui/Pages/ConversationPage.xaml.cs) | .NET MAUI on Android and Windows; New, optional Resume, Mute and End, foreground keep-awake and bounded WebRTC recovery | Resume requires matching runtime changes; see [voice lifecycle](docs/architecture.md#voice-call-lifecycle) |
| [Kubernetes chart](charts/tutorizr/README.md) | Single-subscriber workload configuration | Published OCI chart; authentication required; defaults to zero replicas |

## Run the Learner Tools Locally

For the planned **0.3.0** upgrade from 0.2.1, follow the
[learner-login, access and progress migration](docs/authentication.md#upgrading-from-021-to-030)
before connecting an existing deployment.

Use a stable .NET 11 SDK and the [local Compose dependency](docker-compose.yml), or an existing dedicated
development Redis instance. Release builds resolve every dependency from
NuGet; Debug builds instead use adjacent source checkouts, as described in the
[host development guide](src/CasCap.App.Server/README.md#development).

Merge the following into the gitignored root `appsettings.Local.Development.json` before starting
the host. These are local-only example credentials, not deployment credentials:

```json
{
  "AppConfig": { "KeyVaultName": "skip" },
  "CasCap": {
    "FeatureConfig": { "EnabledFeatures": "Mcp" },
    "CachingConfig": {
      "RemoteCacheConnectionString": "localhost:6379,abortConnect=false"
    },
    "ApiAuthConfig": { "Username": "demo", "Password": "demo" }
  }
}
```

From the repository root:

```powershell
docker compose up -d --wait
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project .\src\CasCap.App.Server\CasCap.App.Server.csproj --configuration Debug --no-launch-profile -- --urls http://localhost:5080
```

An MCP client can then discover tools at `http://localhost:5080/mcp` with HTTP Basic authentication.
Learner invocations also require trusted runtime login context; see the
[ownership contract](docs/authentication.md#runtime-to-tutor-host). For offline persistence verification,
use the [synthetic MCP tests](src/CasCap.App.Server.Tests/README.md#running), not an existing learner's account.
`/healthz` is anonymous. This path starts no Signal subscriber and requires no cloud provider.
The [host README](src/CasCap.App.Server/README.md) gives the tool contract, configuration precedence
and full chat prerequisites.

## Run the Voice Client

Use a stable .NET 11 SDK with MAUI 11 tooling. The client targets `net11.0-android` (minimum API 29)
and, on Windows only, `net11.0-windows10.0.19041.0` as an unpackaged development app. Its direct
MAUI Controls dependency is held at `11.0.10`; Microsoft Extensions dependencies use `11.0.1`.

The voice client needs a runtime that brokers realtime calls and a public client registration, as
described in the [authentication guide](docs/authentication.md#voice-client-sign-in). Release builds
use the published `CasCap.AgentRuntime.Client` `1.9.4`; Debug builds use an adjacent Agentizr checkout.
This pin includes agent discovery, login-owned tool context, optional tool activity and the
negotiated definition revision used for local feedback.

- **Windows:** set the settings in user secrets, or use the [Debug-only local JSON overlay](docs/authentication.md#client-configuration),
  then start the `Windows Machine` profile.
- **Android:** deploy a Debug build to an emulator or phone, or build a sideload APK with
  `./build-apk.ps1 -Install` when packaging and device deployment are intended. Enter the settings on the app's
  **Settings** tab.
  For unpublished adjacent sources, use `./build-apk.ps1 -Configuration Debug` with an updated
  shared APK helper; Release remains the default. Set an optional local output folder in
  `build-apk.local.psd1` using the [example](build-apk.local.psd1.example); `-OutputDirectory`
  overrides it. The signed APK is copied there after local staging. Both platforms share speech pace, capability
  checks and Technical Log. Windows-local JSON settings are never included in the APK.

## System Context

tutorizr gives an Agentizr tutor agent its channels and its learner-progress tools. The
[architecture drilldown](docs/architecture.md) opens this box into its containers and components
and describes the artifact publication flow. The [authentication guide](docs/authentication.md)
explains learner sign-in in the voice client, the host's runtime identity and the protected MCP
endpoint.

```mermaid
flowchart LR
    classDef system fill:#dbeafe,stroke:#1d4ed8,color:#1e3a8a
    classDef person fill:#ede9fe,stroke:#6d28d9,color:#2e1065
    classDef external fill:#fef3c7,stroke:#d97706,color:#78350f

    admins([Administrators in a Signal group]):::person <-->|Signal| gateway[Signal gateway]:::external
    voiceLearner([Learner on a phone or PC]):::person <-->|speech| client
    gateway -->|"gRPC deliveries"| tutorizr[tutorizr<br/>tutor host]:::system
    tutorizr -->|"REST replies"| gateway
    tutorizr -->|"streamed agent runs"| runtime[Agentizr agent runtime<br/>tutor definition, sessions]:::external
    runtime -->|"MCP tools; learner calls carry login context"| tutorizr
    tutorizr -.->|"optional transcription and speech"| speech[Speech providers]:::external
    client[tutorizr live voice client<br/>proof of concept]:::system <-->|"realtime audio"| realtime[Azure OpenAI realtime model]:::external
    client -->|"call setup and hang-up"| runtime
```

`Comms` and `Mcp` can run independently or together. Full chat requires a configured gateway group,
runtime agent definition/session and runtime authentication where enforced. Run only one Comms
subscriber for the group, with non-overlapping rollouts. When both features are enabled, the host
also exposes the shared poll tools; MCP-only mode exposes just the seven learner tools.

The live voice client sends its WebRTC offer and optional voice-conversation reference to Agentizr's
brokered realtime calls; the runtime applies the tutor definition and calls login-owned learner tools.
Signal remains an admin/debug path without learner ownership.
The [voice lifecycle](docs/architecture.md#voice-call-lifecycle) explains connection
recovery, screen changes and explicit resumption.

## Contributing Changes

Small fixes go straight through Copilot. Larger changes start with a short specification; the central
[spec-driven development guide](https://github.com/f2calv/.github/blob/main/docs/spec-driven-development.md)
explains the routes. This repository adds only its [own principles](.specify/memory/constitution.md#project-principles)
and [specifications](specs/).

## Languages and the Example Tutor

| Layer | Tied to a particular language? | Where it is defined |
| --- | --- | --- |
| Teaching behaviour, persona and curriculum | Yes, per tutor | The tutor's Agentizr agent definition, published with [`IAgentDefinitionAdminClient`](https://github.com/f2calv/agentizr/blob/1.9.4/src/CasCap.AgentRuntime.Client/Abstractions/IAgentDefinitionAdminClient.cs) |
| Conversation turns and sessions | No | [`IAgentRuntimeClient`](https://github.com/f2calv/agentizr/blob/1.9.4/src/CasCap.AgentRuntime.Client/Abstractions/IAgentRuntimeClient.cs), called by the [Comms responder](https://github.com/f2calv/signalizr/blob/1.3.2/src/CasCap.Comms/Abstractions/ICommsResponder.cs) |
| Chat, voice notes and live voice | No | Signal through [signalizr](https://github.com/f2calv/signalizr); speech through [`IVoiceTranscriptionService`](https://github.com/f2calv/CasCap.Api.Voice/blob/0.3.1/src/CasCap.Api.Voice/Abstractions/IVoiceTranscriptionService.cs) and [`IVoiceSynthesisService`](https://github.com/f2calv/CasCap.Api.Voice/blob/0.3.1/src/CasCap.Api.Voice/Abstractions/IVoiceSynthesisService.cs); the live voice client |
| Learner-progress tools | No; designed for language learning | [`TutorMcpQueryService`](src/CasCap.App.Server/Services/TutorMcpQueryService.cs) over [`ILearnerStore`](src/CasCap.App.Server/Abstractions/ILearnerStore.cs): CEFR levels, spaced-repetition terms and mistakes |

The learner tools track vocabulary practice, recurring language mistakes and estimated proficiency
on the CEFR scale. CEFR is language-specific, not German-specific; the target level is configurable.
Language and curriculum belong to the tutor definition, while the host persists learner progress.

## Voice and Data Boundaries

Both speech modes are disabled in [the tracked settings](appsettings.json). Enable voice only with
the selected backend and required native audio tooling configured. Transcription supports Whisper
ASR, whisper.cpp or Azure AI Speech; spoken replies support Azure Speech, Azure OpenAI or Piper.
Other synthesis enum values are not implemented adapters. Follow the
[voice provider and runtime guide](https://github.com/f2calv/CasCap.Api.Voice/blob/main/src/CasCap.Api.Voice/README.md)
instead of treating a provider name as a deployed service.

Successful voice transcription replaces the agent prompt; the audio is not forwarded to the runtime
by this path. Chat text and transcripts reach the runtime, learner tools persist content in Redis,
and audio/text reaches the selected speech backend. Local learner tools do not log learner content.
The separate communications pipeline can disclose content to the operator's monitor group when
`MonitorContentEnabled` or `EchoTranscriptToDebugChat` is enabled; both default to `false`.

The live voice client streams microphone audio to Azure OpenAI only while a session is active and
shows transcripts transiently. **Replay** plays the original received tutor clip, not new speech.
Up to ten clips (16 MiB total) stay in memory. Resume the same retained lesson to replay
earlier clips. Starting a new lesson, clearing messages or closing the app discards them.
For calls without retention, End discards them immediately. A bar beside the
play icon marks an interrupted clip. Tap the blue stop icon to end replay early.
The app does not save audio or transcripts to disk.
Thumbs up/down saves only the rating, reply ID and tutor revision on this device for 30 days.
The selected thumb turns green or red after a successful save.
Rating requires a runtime and client that report the call's revision. See the
[voice client details](docs/architecture.md) for limits and cleanup.
The Tutor page distinguishes learner and tutor messages, shows concise connection progress and an
elapsed timer from audio connection until hang-up (including reconnecting time). Use **Copy** on a
message or **Copy conversation** in the page menu to copy visible text without speaker prefixes.
**Show my transcript** is off by default; hidden learner messages remain in memory and can be shown
later. **Clear messages** clears both visible and hidden messages, not the ongoing call or retained Resume context. Clipboard
content leaves the app's transient transcript boundary; clear it when using a shared device.
Each bubble shows the device-local time when its completed transcript arrived, as `HH:mm:ss`; copied text
does not include the time.
On Android, the client requests microphone and notification permission and starts a foreground
service for each lesson when notification permission is granted. Its ongoing notification offers
Mute and End, and Android media controls offer microphone mute/unmute and end actions on supported
lock screens. Muting does not stop tutor audio. Lock-screen availability depends on the device and
its notification settings. The microphone can remain on while the screen is locked or another app is
visible. This WebView-based background mode is
experimental and requires physical-device validation: Android or the WebView can still interrupt
the call. If lesson notifications are disabled, Android falls back to foreground-only calls.

On Windows, minimising the window or switching apps keeps the call running. **The microphone
stays live unless muted.** Use **Mute** before switching away for privacy, or **End** to hang up.
See the [voice lifecycle](docs/architecture.md#voice-call-lifecycle).

With a compatible runtime and reviewed tutor, the Debug client shows the call limit before
opening the microphone. Setup counts against the limit. Elapsed time starts on connection.
A quiet tone marks each five minutes of practice. **Mute** stops input, not tutor playback
or the timer. If confirmation fails, **Retry** checks delivery without unmuting.

After 60 seconds of uninterrupted quiet during an unmuted, connected lesson with lifecycle
controls, the app asks "Still there?" and shows it as a local **App** notice in the transcript.
This is not a tutor turn. The call ends after 90 seconds of uninterrupted quiet, measured from
the original start of silence. External sound restarts the quiet period.

During a call, **Speech pace** offers Slow (0.8x), Normal (1.0x), and Fast (1.2x).
Tutorizr highlights your selection and requests the change between replies. If the provider
doesn't confirm a sent request, the selection remains highlighted but is marked as not verified.
The setting applies only to the current call and does not change the tutor's language level.
With a compatible runtime, the Debug client offers optional Resume with limited conversation text
and speech timing saved without automatic expiry. Retention starts off and requires fresh opt-in.
The device keeps an opaque reference and the retention choice. In the last minute, a visible
countdown and increasingly frequent quiet beeps signal a required break. At zero, audio stops.
Choose **Finish lesson** or, if eligible, **Continue lesson** to open a new call with the
saved exercise. If the context is unavailable, **New lesson** starts fresh. Neither happens
automatically. See the [retention boundaries](docs/architecture.md#optional-conversation-continuity).
The **Commands** tab lists spoken controls for supporting tutors, including level changes
and skipping a question. Saying **Tutor end** pauses teaching without muting the microphone
or stopping the call. Tap **End** to disconnect.

The Technical Log stores up to 25 call setup results and 200 content-free audio diagnostic events
on the device until cleared, with no audio or transcript recording. See the
[diagnostic measurements and limitations](docs/architecture.md#optional-conversation-continuity).
Its separate
tool-activity switch is off on launch and enables live, payload-free metadata for the next call;
that activity stays in memory only. Android app data, including preferences, is removed on uninstall.

## License

[MIT](LICENSE).
