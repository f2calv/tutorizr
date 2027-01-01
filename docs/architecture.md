# Architecture

This drilldown opens the tutorizr host from the [System Context](../README.md#system-context) into its
containers and components, then follows one learner turn and the spaced-repetition lifecycle.
Tutorizr is a language-agnostic language-learning app using realtime AI models.
Teaching behaviour, persona and language live in the tutor's agent definition in the
[Agentizr agent runtime](https://github.com/f2calv/agentizr/blob/1.9.4/docs/architecture.md), not in
this host, so the same containers support different languages; German is only the first example.

## Containers

One image provides the host. `CasCap:FeatureConfig:EnabledFeatures` selects the `Comms` role, the
`Mcp` role or both; the [chart](../charts/tutorizr/README.md) runs a single replica so only one Comms
subscriber exists. Redis holds the learner state and the communications pipeline's delivery state.
The live voice client is a separate Android and Windows application and is not deployed by the chart.

```mermaid
flowchart LR
    classDef container fill:#dbeafe,stroke:#1d4ed8,color:#1e3a8a
    classDef store fill:#e5e7eb,stroke:#4b5563,color:#111827
    classDef person fill:#ede9fe,stroke:#6d28d9,color:#2e1065
    classDef external fill:#fef3c7,stroke:#d97706,color:#78350f

    admins([Administrators in a Signal group]):::person <-->|Signal| gateway[Signal gateway<br/>signalizr]:::external
    voiceLearner([Learner on a phone or PC]):::person <-->|speech| client
    subgraph tutorizr [tutorizr]
        host[Tutor host<br/>ASP.NET Core; Comms and Mcp roles]:::container
        redis[(Redis<br/>learner state, delivery deduplication)]:::store
        client[Live voice client<br/>.NET MAUI on Android and Windows, proof of concept]:::container
        host -->|hashes and sorted sets| redis
    end
    gateway -->|"gRPC deliveries"| host
    host -->|"REST replies"| gateway
    host -->|"streamed agent runs"| runtime[Agentizr agent runtime]:::external
    runtime -->|"MCP, Basic auth; learner calls carry login context"| host
    host -.->|"optional transcription and speech"| speech[Speech providers]:::external
    client -->|"call setup and hang-up, delegated token"| runtime
    client <-->|"WebRTC audio and transcripts"| realtime[Azure OpenAI realtime model]:::external
    runtime -->|"session, instructions and tool control"| realtime
```

The client signs the learner in through its public client registration and posts a WebRTC offer to
Agentizr's realtime calls endpoint ([agentizr#29](https://github.com/f2calv/agentizr/pull/29)). Agentizr
applies the tutor definition, negotiates the call with Azure OpenAI and runs the learner tools over the
same MCP endpoint as administrative tools. The runtime captures an opaque app-scoped login identity
for learner calls; Signal's machine-only runs cannot access learner records. The client never sees
instructions, tool arguments, results or provider credentials; it may opt into tool activity metadata.

## Host Components

The host owns the learner tools and their store. The communications pipeline and poll tools come
from the [`CasCap.Comms.AI` package](https://github.com/f2calv/signalizr/blob/1.3.2/src/CasCap.Comms.AI/README.md)
published by signalizr; this repository only registers them. `AppHost` is the composition root that
wires the components below by feature.

```mermaid
flowchart TB
    classDef component fill:#dbeafe,stroke:#1d4ed8,color:#1e3a8a
    classDef packaged fill:#dcfce7,stroke:#15803d,color:#14532d
    classDef store fill:#e5e7eb,stroke:#4b5563,color:#111827
    classDef external fill:#fef3c7,stroke:#d97706,color:#78350f

    subgraph host [Tutor host]
        mcp[MCP endpoint<br/>Basic auth, /mcp]:::component
        tools[Learner tools<br/>seven MCP tools]:::component
        schedule[Vocabulary schedule<br/>Leitner boxes]:::component
        store[Learner store<br/>ILearnerStore]:::component
        owner[Learner ownership<br/>authenticated request context]:::component
        comms[Comms pipeline<br/>ICommsResponder]:::packaged
        polls[Poll tools<br/>Comms role only]:::packaged
        mcp --> tools
        mcp --> polls
        tools --> schedule
        tools -->|ILearnerStore| store
        store -->|qualify every key| owner
    end
    store --> redis[(Redis)]:::store
    comms -->|deduplication| redis
    comms <-->|"gRPC and REST"| gateway[Signal gateway]:::external
    polls -->|"REST polls"| gateway
    comms -->|"streamed runs"| runtime[Agentizr agent runtime]:::external
    runtime -->|"tool calls"| mcp
```

Blue components are implemented here; green components are registered from the `CasCap.Comms.AI`
package.

## Code Map

| Component | Responsibility | Code location | Provides | Requires |
| --- | --- | --- | --- | --- |
| MCP endpoint | Stateless Streamable HTTP with Basic authentication; rejects browser origins | `src/CasCap.App.Server/AppHost.Mcp.cs`, `AppHost.Endpoints.cs` | `/mcp`, `/healthz` | `ApiAuthConfig` |
| Learner tools | Validates and bounds tool input, returns structured learner results | `Services/TutorMcpQueryService.cs`, `Models/` | Seven `[McpServerTool]` methods | `ILearnerStore`, Vocabulary schedule, `TimeProvider` |
| Vocabulary schedule | Normalizes terms and computes Leitner review transitions | `Services/VocabularySchedule.cs` | `CreateNew`, `Review`, `Normalise` | None |
| Learner store | Persists level, vocabulary and a bounded mistake window per login | `Abstractions/ILearnerStore.cs`, `Services/RedisLearnerStore.cs` | `ILearnerStore` | Redis, learner ownership |
| Learner ownership | Requires authenticated runtime assertion and qualifies every key; request-scoped | `Services/LearnerMcpContext.cs` | Opaque learner ID, qualified keys | Authenticated HTTP context |
| Comms pipeline | Subscribes to the chat group, deduplicates, runs agent turns and queues replies | `CasCap.Comms.AI` package, registered in `AppHost.Features.cs` | [`ICommsResponder`](https://github.com/f2calv/signalizr/blob/1.3.2/src/CasCap.Comms/Abstractions/ICommsResponder.cs) | Signal gateway, [`IAgentRuntimeClient`](https://github.com/f2calv/agentizr/blob/1.9.4/src/CasCap.AgentRuntime.Client/Abstractions/IAgentRuntimeClient.cs), Redis |
| Poll tools | Creates and reads chat-group polls for the agent | `CasCap.Comms.AI` package, registered in `AppHost.Features.cs` when `Comms` is enabled | Poll `[McpServerTool]` methods | Signal gateway |
| Voice call page | Signs in before media starts, manages call lifecycle, exchanges SDP and displays transient transcripts | `src/CasCap.App.Maui/Pages/ConversationPage.xaml.cs`, `Services/TutorCallService.cs`, `TutorApp.xaml.cs`, `Views/TranscriptMessageLayout.cs`, `Platforms/Android/TranscriptMessageLayout.Android.cs` | New, Resume, Mute and End | Agent Runtime realtime call methods, `MsalAccessTokenProvider`, window lifecycle and MAUI `DeviceDisplay` |
| Call media | Opens the microphone, plays tutor audio, forwards transcripts and allows twenty seconds for a transient disconnect to recover | `src/CasCap.App.Maui/Resources/Raw/wwwroot/index.html` | `createOffer`, `acceptAnswer`, `setMuted`, `hangUp` | Platform microphone permission and WebRTC |
| Android lesson service | Keeps the user-initiated lesson in a foreground service and offers media and notification controls | `src/CasCap.App.Maui/Platforms/Android/LessonForegroundService.cs`, `ConversationPage.Android.cs` | Mute, Unmute and End actions | Android microphone and notification permissions, activity-owned WebView |

## Voice Call Lifecycle

Foreground calls keep the screen awake without changing the device timeout setting. Settings-tab
navigation preserves the call. When notifications are enabled, Android starts a microphone and
playback foreground service before opening media; its notification and media session expose microphone
mute/unmute and end controls. Muting leaves tutor playback active. Lock-screen presentation depends on
the device and notification settings; the media metadata contains no lesson content.
Locking or switching apps does not intentionally mute or end that lesson. Windows keeps
the call and current mute state when minimised. Only Android app switches without notifications
use the ten-second background grace: microphone transmission is paused
immediately and a current tutor reply can finish. Window destruction ends media on either platform.

```mermaid
stateDiagram-v2
    [*] --> Disconnected
    Disconnected --> Connecting: New or optional Resume
    Connecting --> Active: sign in, confirm applicable limit, exchange SDP
    Connecting --> Error: permission, sign-in, provider or setup timeout
    Connecting --> Disconnecting: End or app stopped after sign-in
    Active --> Active: Tutor or Settings tab, Mute or Unmute
    Active --> Active: Android lock or app switch, service active
    Active --> Active: Windows minimise or app switch, mute state unchanged
    Active --> Active: foreground-only app switch, microphone paused then restored
    Active --> Reconnecting: WebRTC disconnected
    Reconnecting --> Active: same peer recovers within 20 seconds
    Reconnecting --> Disconnecting: 20 seconds elapsed or peer failed
    Active --> Disconnecting: End, peer failed or window destroyed
    Active --> Disconnecting: 90 seconds of uninterrupted quiet
    Active --> Disconnecting: mandatory deadline
    Reconnecting --> Disconnecting: mandatory deadline
    Disconnecting --> Break: confirmed maximum duration
    Break --> Disconnected: Finish lesson
    Break --> Connecting: explicit eligible Continue or New
    Active --> Disconnecting: foreground-only grace elapsed and playback finished
    Disconnecting --> Disconnected: release microphone and report call summary
    Disconnecting --> Suspended: background or manual lock
    Suspended --> Connecting: foreground, then explicit New or Resume
    Error --> Connecting: explicit New or Resume
```

Keep-awake applies while connecting after sign-in, active or reconnecting, and only while the app
window is foregrounded. It is released immediately on end, error, deactivation or suspension.
It prevents automatic screen-off, not the power button, operating-system policy or process death.
Interactive sign-in deliberately opens the system browser before media capture, so that expected
background transition does not cancel sign-in. Switching tabs does not call hang-up.

| Event | Behaviour |
| --- | --- |
| New | Creates a new model conversation; the retention switch is off by default |
| Resume | Opens a new WebRTC connection with the last retained voice context, not a continuation of an old audio socket |
| Temporary disconnect | Displays Reconnecting and keeps the existing peer for up to 20 seconds; repeated disconnect notifications do not restart the deadline |
| Recovery within the deadline | Returns to Listening; it neither creates a call nor replays history |
| Terminal connection failure or recovery timeout | Releases media, reports the lost connection and enables New or eligible Resume |
| End during setup | Cancels setup, waits for it to settle and ends any call created during the race |
| Windows minimise or app switch during a call | Releases screen keep-awake without starting the foreground-only timeout. Playback, microphone mute state and lesson limits continue unchanged. |
| Android lock or app switch, notification permission granted | Releases screen keep-awake; the service remains active and preserves the existing microphone and mute state |
| Android lock or app switch, notification permission denied | Lock ends media; an app switch uses the ten-second grace described below |
| Android notification or media action | Mute or unmute updates the WebView, notification and media session; End closes the call |
| Foreground-only app switch | Releases keep-awake and disables microphone transmission, preserving manual mute and the current reply |
| Foreground-only brief return | Keeps the same call, timer and WebRTC connection; restores transmission only if not manually muted |
| Foreground-only ten-second grace expires | Closes media once current playback finishes, requests runtime hang-up and enables New or Resume |
| Window destroyed | Ends media immediately and leaves an explicit resume opportunity |
| Reactivation after hang-up | Does not reopen the microphone; the learner presses Resume or New |
| Settings tab | Does not end the call; changing the agent or connection settings is blocked until it ends |
| App killed | No client shutdown callback is guaranteed; the runtime's existing call ceiling/control-loss policy still applies |

Hang-up requests have a ten-second client deadline. If the network is unavailable, the UI reports
that the connection was lost; closing local media does not prove that the server received the
request. Provider/control loss or the runtime's existing maximum duration remains the fallback.
The Android service starts while the app is visible, after microphone and notification permission
are granted. If lesson notifications are disabled, the client explains that background calls are unavailable
and uses its previous foreground-only lifecycle.
This is an experimental WebView-based implementation, not a guarantee: the operating system may
suspend the WebView, stop playback or kill the process. Window destruction still ends the call.
In foreground-only mode the background deadline is checked on return as well as by a timer, so a
delayed timer cannot revive an expired idle call.

### Negotiated lesson controls

In Debug, the client previews the applicable limit and verifies its revision at setup.
Elapsed time starts on connection; remaining time includes setup and cannot increase on
recovery. Five-minute reminders yield to countdown cues at 60, 30, 15, 10, 5, 4, 3, 2 and
1 seconds remaining. Missed cues are not replayed. At zero the client stops media and
reads the summary rather than sending a learner End. Only confirmed mandatory expiry
offers the break screen. Continue requires eligible retained context and a new call.

Manual mute closes input immediately while the tutor can finish playback. A pending mute
keeps input off; Retry reconciles the same update. Recovery does not override manual mute.
On output loss, restore playback explicitly before unmuting. These controls do not implement
[automatic recovery after a lost call](https://github.com/f2calv/tutorizr/issues/46) or a
[learner-controlled pause](https://github.com/f2calv/tutorizr/issues/56).

The quiet clock runs only while connected, unmuted, with available audio and no input,
external sound or tutor playback. The 60-second local prompt appears as an App message,
not a tutor turn. Windows synthesises it locally and plays it through the call WebView.
At 90 seconds of uninterrupted quiet the client requests an inactivity end. Mandatory
expiry takes precedence. Neither private control notices nor local prompts enter replay.

### Optional Conversation Continuity

The retention switch in **Settings** opts new calls into server-side voice text retention. It
defaults to off and stays selected across restarts until changed. **Resume** explicitly continues an already retained call.
With fresh opt-in, Agentizr stores at most 40 utterances and 32,768 characters without age-based
expiry, plus the last speech and call end times. Turning off retention does not delete prior text.
No audio or raw tool outputs are retained; interrupted assistant utterances are omitted rather
than replaying words the learner may not have heard. This is bounded conversational continuity,
not lossless audio replay or an unlimited transcript archive.

The device stores an opaque conversation reference scoped to the endpoint and configured
tutor profile, along with the retention choice, so Resume can survive an app restart. The server independently checks the validated
tenant, issuer and user identity, active definition and retention policy. A missing, foreign, busy
or definition-incompatible conversation is an explicit conflict, never a silently fresh session.
New replaces the device's last reference after successful setup without deleting earlier server
projections. The app keeps the transcript in memory only. After an app restart, **Resume** shows the saved text
again, marked **Earlier**, without replay or rating. Saved learner messages follow **Show my transcript**.
It retains the last 40 messages, including hidden ones and local notices, as theme-aware chat bubbles: learner bubbles and text
align right in green; tutor bubbles and text align left. Bubbles span nearly the full conversation
width. Each shows the device-local time at which its completed transcript arrived, as `HH:mm:ss` at
the bottom right; this is not necessarily the time speech began or was heard. Adjacent bubbles have an eight-unit vertical
gap. **Show my transcript** is off by default; learner messages remain in memory and can be revealed
until evicted or cleared. Visible speaker subtitles are omitted; screen readers retain the speaker. Copying returns only
message text, without a You/Tutor prefix. Each bubble has a compact, theme-aware copy icon with a
48-unit tap target and a speaker-specific screen-reader label. Native labels reserve space beside
the icon only for the opening lines; remaining text flows underneath and around the bottom timestamp.
Text fitting uses a detached native measurement label to avoid invalidating the bubble during
prefix measurements. On Android, its layout parameters are initialized before measured text changes.
Individual messages or the currently displayed conversation can be copied explicitly to the system clipboard;
the app does not log the text or save it to device storage. Clipboard retention and synchronization
are controlled by the operating system, not the app.

Recent tutor replies can be replayed locally. The media page records only the incoming
WebRTC audio track between output buffer events, never the microphone. It matches
clips by response ID within the call, not transcript arrival order. The cache holds at
most ten clips and 16 MiB of encoded data; a single oversized clip is discarded.
Interrupted clips have a bar beside the play symbol. Missing audio, unsupported recording
and eviction leave no play button. Provider event timing can differ from device
playback: a clip does not prove exactly what was audible. Replay temporarily disables
microphone transmission, respects manual mute and yields to live output. Clearing
messages, switching tutors, starting a new lesson or destroying the media page discards
clips. End stops playback and the microphone. Only resumable lessons keep clips in memory
across calls. Resume checks the retained conversation identity locally; replay uses the
current connection for playback and the original call generation plus response ID for
clip lookup. The limits apply across all calls in the lesson. No audio is uploaded by replay.

Playback and rating icons update in place without replacing transcript rows or triggering
the scroll-to-latest behaviour for new messages. Thumbs up/down saves only the selected
reply ID, its call's definition revision and
the rating in app-private device storage. A later rating replaces the previous one.
Only a successful save changes the selected icon and announces the rating to a screen
reader. A failed write shows a retry alert and leaves the previous selection intact.
Expired files are removed after 30 days on the next conversation page appearance
or rating. Clearing the transcript does not delete ratings. Nothing is sent to the
server or to issue tracking. Without an item ID or a revision supplied at negotiation,
rating is unavailable; the client does not substitute the currently active revision.
Both Debug and Release use the revision returned when the call was negotiated.

**Clear messages** clears all transient messages, including hidden ones. It neither interrupts the current
call nor discards the device's Resume reference or deletes server-retained context.

The Tutor page shows concise sign-in, microphone, runtime and audio-connection progress without
exposing diagnostic payloads. Its monotonic elapsed timer begins when WebRTC reports connected,
includes temporary reconnects, freezes when hang-up starts and resets for every New or Resume
connection. It is elapsed call time, not measured learner/tutor speaking time or a server countdown.

Retaining a knowledge-enabled call requires permission and a current, compatible document set
that allows retention. The service rechecks this at creation, even after a successful preview. Voice context
stays separate from text-session history. Until the new contract is published, use Debug with
the matching runtime for retained calls and negotiated timing.

In **Settings**, **Check tutor capabilities** asks a supporting Agentizr runtime for the active
definition's voice, document knowledge and retention flags. It uses the existing voice sign-in and
does not start a call, grant knowledge access, or check whether a particular conversation can resume.
If the runtime does not support the lookup, the app leaves the capability status unknown.
The lookup preserves any runtime URL path prefix, matching voice-call routing. HTTP 404 is reported
explicitly rather than being displayed as an empty capability list.

On Windows and Android, **Find available agents** lists discoverable definitions with the caller's
voice and text capabilities. Selecting an agent takes effect for the next call and is blocked while
any call is starting, active or ending. The choice is stored per connection profile; switching clears
the transient transcript and restores only that agent's own conversation reference. An agent may be
listed without voice access. Manual configuration remains available when discovery is unavailable.
Discovery requires a runtime and shared client package that support the agent listing endpoint.

The **Commands** tab is an offline reference, not a speech recogniser. Supporting tutor
definitions interpret Tutor start, resume, end, status, repeat, hint and restart. **Tutor status**
reports the exercise level, not a proficiency score. **Tutor bump level** and **Tutor drop level**
move one band within A1, A2 and B1. **Tutor skip** and **Tutor defer** move on without scoring
the skipped question. The tutor owns level selection and correction limits. Saying **Tutor end**
pauses teaching only. The microphone, billing and inactivity and mandatory limits remain
in effect. Use **Mute** to stop microphone submission or tap **End** to disconnect.

The **Technical Log** tab stores the last 25 call setup outcomes across app restarts,
including the mode, stage, duration and HTTP status when available. It can be copied or cleared.
It does not include credentials, endpoints, response bodies, transcripts or tool output.
The same tab automatically retains the latest 200 content-free **audio diagnostics** events.
These include response generation status, transcript arrival (not its text), audio-buffer
start/stop/clear, microphone state, connection changes, remote-track events and browser playback
state/errors. Call, response and item numbers are local aliases, not provider identifiers; call
numbers are scoped to the current web-view instance and must be read alongside UTC timestamps.
Audio-buffer elapsed time measures the observed server-event interval, not exact received audio
duration or verified speaker playback. A generation-completed event can precede the buffer stopping.

While media is open, WebRTC receiver statistics are sampled every two seconds without recording
audio. Available counter deltas cover received/lost packets, concealed/received samples and sample
duration; jitter and average jitter-buffer delay are also included. Missing browser fields remain
absent, not zero. Counter resets establish a new baseline; lost-packet deltas can legitimately be
negative. Routine quality snapshots are saved at most every thirty seconds, plus the latest sampled
interval and its age at hang-up. They are receive-track measurements, not exact per-reply totals.
Concealment of at least 5% of samples over an interval containing at least one second of samples
produces a Warning on transition, with Information on recovery; it is not proof of an audible fault.
Playback/provider errors, failed or incomplete responses, disconnected/failed connections,
unexpected track endings and unavailable statistics are visible warnings. Ordinary interruptions
are diagnostic events, not errors. Diagnostics never change response generation or audio playback.
The device log is the durable destination, independent of logger filtering. Enabled events also
reach the existing Debug-build logger, with routine events at Debug and call closure/recovery at
Information; no global logging level is raised. No telemetry upload,
audio/transcript storage, SDP, network addresses, device identities or raw provider errors are added.

The separate tool activity switch is off on launch and applies to the next call. The app polls
runtime-confirmed metadata every two seconds and displays the latest opted-in call in memory only.
Each event shows the tool name, outcome, relative time and duration, never arguments or results.
The view reports truncation, unavailable diagnostics and incomplete final snapshots. Copy includes
all three sections; Clear removes the device's setup/audio entries and displayed activity without deleting the
runtime's temporary record or replaying cleared events on the next poll.
On Android, uninstalling the app removes its saved preferences and log; backup is disabled.

Release builds pin the verified Agent Runtime `1.9.4` client and contracts, including negotiated
call controls, capability lookup, discovery, caller identity and tool activity. Debug uses the adjacent runtime checkout.
Building the APK does not upgrade a deployed server. Use a compatible runtime with its required
database migrations applied separately by an authorized operator. Leave retention, resume and
activity disabled against older runtimes that do not support those endpoints.
For learner ownership and existing shared progress, follow the
[0.3.0 migration guide](authentication.md#upgrading-from-021-to-030).

### Verification

`node --test tests/call-media.test.cjs` exercises the exact twenty-second boundary, repeated
disconnects, recovery, terminal failure, stale callbacks, hang-up cleanup and late microphone
permission completion without a device or Azure. Agentizr's focused tests cover bounded replay,
provider acceptance, durable PostgreSQL state, ownership and expiry.

Device acceptance still needs a real call with headphones: manually lock the screen, speak and
listen for an extended period, switch apps, use notification Mute and End, and test with
notifications disabled. Also exercise network handover, a disconnect beyond twenty seconds,
audio interruptions, activity destruction and resume after restarting the app. No automated test
claims to prove Android vendor power management, WebView background media or live model recall.

## Runtime Scenarios

### Learner Turn with a Tool Call

The tutor agent decides which learner tools to call; the host only persists and returns data for
the authenticated login. Conversation retention is independent of learner ownership.

```mermaid
sequenceDiagram
    autonumber
    actor learner as Learner
    participant client as Voice client
    participant model as Realtime model
    participant runtime as Agentizr agent runtime
    participant tools as Learner tools
    participant store as Learner store

    learner->>client: sign in, then New with retention off
    client->>runtime: delegated call setup
    runtime->>runtime: capture app-scoped login identity
    learner->>model: spoken answer over WebRTC
    model->>runtime: record_vocabulary_review function call
    runtime->>tools: authenticated MCP call with captured login identity
    tools->>store: ILearnerStore.GetVocabularyAsync
    alt term is known
        tools->>store: ILearnerStore.SaveVocabularyAsync
        tools-->>runtime: updated schedule
    else unknown term
        tools-->>runtime: McpException
    end
    runtime-->>model: tool result
    model-->>learner: spoken reply over WebRTC
```

## Spaced-Repetition Lifecycle

A vocabulary word or phrase moves through five Leitner boxes. The interval waited after
a correct answer depends on the box the term reaches.

```mermaid
stateDiagram-v2
    [*] --> Box1: add_vocabulary, due now
    Box1 --> Box2: correct, due in 2 days
    Box2 --> Box3: correct, due in 4 days
    Box3 --> Box4: correct, due in 8 days
    Box4 --> Box5: correct, due in 16 days
    Box5 --> Box5: correct, due in 16 days
    Box2 --> Box1: incorrect, due in 10 minutes
    Box3 --> Box1: incorrect, due in 10 minutes
    Box4 --> Box1: incorrect, due in 10 minutes
    Box5 --> Box1: incorrect, due in 10 minutes
    Box1 --> Box1: incorrect, due in 10 minutes
```

## Publication Flow

The [CI workflow](../.github/workflows/ci.yml) validates pull requests without publishing images
or charts. On the default branch it publishes both artifacts before creating the immutable release.
Publication does not install the chart or deploy the host.

Separate MAUI jobs publish Android and Windows packages. Same-repository human pull requests also
build and sign a sideload APK with the configured keystore; these are packaging runs, not compile-only
validation. The shared Android workflow skips Dependabot entirely, including the unsigned-bundle
job. Packaging and signing permission must therefore be established before triggering this workflow.

```mermaid
flowchart TD
    Source[Pull request or default-branch source] --> Version[Resolve release version]
    Source --> Lint[Repository lint]
    Source --> Helm[Chart lint and schema checks]
    Version --> Build[Release build and offline tests]
    Build --> Image[Build image on every supported architecture]
    Version --> Image
    Image --> Chart[Package and validate umbrella chart]
    Version --> Chart
    Chart --> Mode{Default branch?}
    Mode -->|No| Validation[Pull-request validation only]
    Mode -->|Yes| Published[Image and OCI chart published]
    Lint --> Release[Create missing immutable release tag]
    Helm --> Release
    Published --> Release
```
