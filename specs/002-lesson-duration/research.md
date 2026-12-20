# Research: Active lessons

Phase 0 for [#28](https://github.com/f2calv/tutorizr/issues/28), 2026-12-20.
Evidence comes from source and published contracts, not a deployed configuration or paid call.
Runtime links below identify the [Agentizr source revision](https://github.com/f2calv/agentizr/tree/303ad71/src)
reviewed, not a claim about the installed client package.

## Which limit actually applies?

**Decision:** Use one runtime policy calculation for preview, creation and enforcement.
For opted-in tutors explicitly select mandatory limits only; do not interpret a missing or
zero duration as unlimited. Preserve unrelated agents' explicit call settings. Remove the
document duration setting and enforcement for every agent. Require a known provider ceiling
and take the earliest of provider and applicable service or agent deadlines. Refine the upper
bound with actual provider expiry during setup, never extend it.

**Rationale:** In Agentizr, `AgentRealtimeConfig` defaults to 30 minutes. Removing a ten-minute
setting alone would therefore substitute another cutoff. `RealtimeCallService` takes the lesser
of that setting and the active knowledge allowance. `RealtimeKnowledgeSessionFactory` reads a
separate document binding (default ten minutes), not a limit on every call. `RealtimeCallSession.Start`
arms a timer before client media connects. [Azure session limits](https://learn.microsoft.com/en-us/azure/foundry/openai/how-to/realtime-audio#session-timeout)
document a 60-minute ceiling, not 60 minutes guaranteed after setup. Neither the incident's cause
nor the deployed policy follows from those defaults.

**Alternatives considered:** A picker, replacing ten with sixty, and automatically opening another
call all fail either the agreed outcome or explicit microphone consent. Before enabling a tutor,
review its current version, provider and service policy. Block activation if a mandatory
bound cannot be established. Keep independent knowledge revocation and access checks.

## Where should time and speech be measured?

**Decision:** The runtime enforces mandatory deadlines even without a client. The app owns the
connected-time clock, local notices and 60/90-second interaction using one call-scoped coordinator
and injected time. Use external microphone sound and tutor playback for the quiet period.
Keep speech detection separate for teaching and Resume. Submit
inactivity as an explicit end reason; close local media even if signalling fails.

**Rationale:** [The current media bridge](../../src/CasCap.App.Maui/Resources/Raw/wwwroot/index.html)
already sees input start, output start, stopped and cleared. Add input stop and expose independent
input/output state; the current listening label cannot distinguish silence from speaking.
Speech detection alone misses non-speech noise. Use the local microphone level signal
after echo cancellation, independent of diagnostic logging. Characterize the device noise
floor and cue leakage on speaker and headset without recording audio.
`response.done` is generation completion, not playback completion. Buffer drain is still a proxy
for what reaches a headset. The [page timer](../../src/CasCap.App.Maui/Pages/ConversationPage.xaml.cs)
is suitable for display only. Use monotonic elapsed time and reschedule from absolute boundaries,
not tick counts. On Android keep the coordinator alive with the existing foreground call; do not
depend on a visible page or browser interval.

**Alternatives considered:** Server-only silence cannot see local mute or media loss immediately.
Model-generated prompts can add turns, alter grading or arrive late. Use short local audio assets
through the active route with equivalent accessible text. Check speaker echo, headset routing
and locked operation on hardware. Never count cue playback as speech or suppress a real reply.
The client is not a billing safeguard if killed: existing runtime cleanup and hard expiry remain.

## How can the tutor receive updates without speaking?

**Decision:** Reuse the runtime's [server control connection](https://learn.microsoft.com/en-us/azure/foundry/openai/how-to/realtime-audio-webrtc#websocket-sideband-and-observer).
Send a small runtime-built system message via `conversation.item.create`, with a unique item ID,
without `response.create`. Require a matching positive acknowledgement. Use only enumerated
state and validated timing. Keep instructions about waiting and grading in the tutor definition.

**Rationale:** The [event contract](https://developers.openai.com/api/reference/resources/realtime/client-events#conversation.item.create)
supports system context. `RealtimeCallSession` already serializes sends and correlates replay
IDs, but currently handles item acknowledgements inside the retention branch. Lifecycle updates
must also work without retention. Exclude them from replay, transcript, learning tools and logs.
Private means not a learner turn, not secret from a WebRTC peer. Include no confidential data.

`RealtimeSessionConfiguration` currently enables automatic replies. For negotiated calls use
[voice activity detection](https://learn.microsoft.com/en-us/azure/foundry/openai/how-to/realtime-audio-session-configuration#voice-activity-detection-and-audio-buffer)
with automatic response creation disabled and interruption support retained. Let the owner
request one response for each eligible committed learner turn, never for a lifecycle item.
Gate tool continuations too. Preserve existing turn detection, pace updates, replay and
knowledge instructions. Verify provider acknowledgements, ordering, interruption, tool calls
and latency on a synthetic provider first, then the approved target. If unsupported, do not
enable this mode. Documentation does not establish deployed model behaviour.

**Alternatives considered:** Updating the full instruction string risks replacing definition
or knowledge rules. Letting the client inject arbitrary prompts gives it unnecessary control.
Leaving automatic responses on risks a reply racing a mute. Do not switch to visible chat
messages if silent updates fail.

## How do calls survive interruptions without becoming a history service?

**Decision:** Distinguish same-call reconnection from explicit Resume. Reuse the authenticated
call registry and both call stores for ordered controls across replicas. Keep only two optional
timestamps with an already retained conversation. Across all agents preserve opt-in and eligibility
checks but remove the 24-hour rejection, lease-driven expiry refresh and age-based purge.
No historical backfill or recovery is required. Keep unrelated call leases and summary cleanup.

**Rationale:** [TutorCallService](../../src/CasCap.App.Maui/Services/TutorCallService.cs) keeps a
conversation reference, not reliable speech times. `RealtimeConversationStore` enforces 24-hour
retention and ownership today. [Current cleanup behaviour](https://github.com/f2calv/agentizr/blob/303ad71/docs/realtime-conversations.md)
means changing the Resume button alone cannot preserve context. Text may now accumulate even
when policy changes prevent replay. Keep bounded replay and disclose the new storage lifetime.
`RealtimeCallRegistry` holds live sockets on the owning replica; a
different replica can receive a control. Its existing remote End path can return a provisional
client-requested reason, so it cannot by itself prove the final reason.

**Alternatives considered:** No new transcript archive, sticky sessions, separate message broker,
or inference from a phone's wall clock. Keep the existing connection grace; bounded recovery,
connected Pause and adaptive greetings remain separate. A changed definition can invalidate a
retained conversation: report that explicitly rather than silently starting over.
