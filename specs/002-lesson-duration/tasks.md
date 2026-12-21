# Tasks: Keep active lessons going

**Input**: [Tutorizr #28](https://github.com/f2calv/tutorizr/issues/28) and [Agentizr #37](https://github.com/f2calv/agentizr/issues/37).

**Prerequisites**: [Plan](plan.md), [specification](spec.md), [research](research.md),
[data model](data-model.md), [lifecycle contract](contracts/lesson-lifecycle.md) and
[validation guide](quickstart.md).

**Tests**: The specification requests controlled boundary checks and separate device evidence.
Write the focused cases first. Obtain approval before running tests, using devices or making
provider calls. No task authorizes publication, deployment, charges or live definition changes.

## Format and paths

Tasks use sequential IDs. `[P]` marks independent work within a phase after its prerequisites.
Story numbers follow the specification; all three are P1. Paths are relative to Tutorizr
unless prefixed `agentizr/`, which denotes the separate Agentizr repository, not a subfolder.
New files are named where proposed. Field citations use the record and field labels in
[Records and ownership](data-model.md#records-and-ownership), including labels with spaces.

## Phase 1: Setup

**Purpose**: Establish the agreed scope and a repeatable development environment.

- [X] T001 Confirm reviewer disposition in `specs/002-lesson-duration/checklists/lesson-lifecycle.md` and recheck the five delivery issues against `specs/002-lesson-duration/spec.md` before coding. Requirements reviewed against #64-#68; proceed by explicit instruction with reviewer markers unchanged.
- [X] T002 [P] Add `src/CasCap.App.Maui.Tests/CasCap.App.Maui.Tests.csproj` to `tutorizr.Debug.slnx` and `tutorizr.Release.slnx` using the existing .NET 11, xUnit v3 and Microsoft.Testing.Platform conventions. Provide a controllable clock and fake audio sink in `src/CasCap.App.Maui.Tests/CallFixture.cs`.
- [X] T003 [P] Extend the synthetic provider fixture in `agentizr/src/CasCap.Backend.Tests/Tests/Unit/RealtimeCallTests.cs` with controllable time, speech and playback events, delayed or missing item confirmations and a record of requested turns.

**Checkpoint**: Resolve material review conflicts before implementation. Use synthetic inputs only.

## Phase 2: Foundational prerequisites

**Purpose**: Provide shared call identity, deadlines, signalling and teardown before story work.

- [X] T004 [P] Specify negotiated and legacy call shapes, stale policy rejection, unauthorized callers, unknown controls and caller-scoped pending/settled summary reads without termination in `agentizr/src/CasCap.App.Server.Tests/Tests/Integration/RealtimeCallProtocolTests.cs`.
- [X] T005 [P] Specify single-owner control delivery, duplicate requests, remote End and owner changes in `agentizr/src/CasCap.App.Server.Tests/Tests/Integration/PostgresRealtimeCallStoreTests.cs`.
- [X] T006 Define the lifecycle and consent negotiation fields in `agentizr/src/CasCap.AgentRuntime.Contracts/V1/CreateRealtimeCallRequest.cs`, `agentizr/src/CasCap.AgentRuntime.Contracts/V1/RealtimeCapabilitiesResponse.cs` and `agentizr/src/CasCap.AgentRuntime.Contracts/V1/RealtimeCallResponse.cs`. Add the ordered request and acknowledgement types beside them in `agentizr/src/CasCap.AgentRuntime.Contracts/V1/RealtimeLifecycleRequest.cs` and `agentizr/src/CasCap.AgentRuntime.Contracts/V1/RealtimeLifecycleResponse.cs`. Apply [data-model.md](data-model.md#records-and-ownership): `Policy preview.Tutor version`, `Policy preview.policy revision`, `Policy preview.mandatory ceiling in seconds`, `Policy preview.reason`, `Policy preview.Resume eligibility`; `Interruption.Call`, `Interruption.sequence`, `Interruption.kind`, `Interruption.observed time`, `Interruption.optional elapsed duration`, `Interruption.acknowledgement`.
- [X] T007 Extend `agentizr/src/CasCap.Backend/Models/RealtimeCallRecord.cs`, `agentizr/src/CasCap.Data/Entities/RealtimeCallEntity.cs` and `agentizr/src/CasCap.Data/AgentRuntimeDbContext.cs` for caller-scoped controls and terminal state. Generate and review the additive migration under `agentizr/src/CasCap.Data/Migrations/`. Apply [data-model.md](data-model.md#records-and-ownership): `Runtime call.Call ID`, `Runtime call.tenant`, `Runtime call.caller`, `Runtime call.agent version`, `Runtime call.optional conversation`, `Runtime call.service start`, `Runtime call.deadline UTC`, `Runtime call.reason`, `Runtime call.owner`, `Runtime call.state`, `Runtime call.final summary`.
- [X] T008 Implement pending control, acknowledgement and terminal-reason operations in `agentizr/src/CasCap.Backend/Abstractions/IRealtimeCallStore.cs`, `agentizr/src/CasCap.Backend/Services/InMemoryRealtimeCallStore.cs` and `agentizr/src/CasCap.Backend/Services/PostgresRealtimeCallStore.cs`. Route through `agentizr/src/CasCap.Backend/Services/RealtimeCallRegistry.cs` with owner-generation checks, independent of tool logging and lease renewal.
- [X] T009 Centralize preview and enforcement policy in `agentizr/src/CasCap.Backend/Services/RealtimeCallService.cs` and `agentizr/src/CasCap.Backend/Models/AgentRealtimeConfig.cs`. Support reviewed mandatory-only tutors, preserve unrelated explicit settings, reject unknown provider ceilings and account for setup time and actual provider expiry.
- [X] T010 Inject time into `agentizr/src/CasCap.Backend/Services/RealtimeCallSessionOptions.cs` and `agentizr/src/CasCap.Backend/Services/RealtimeCallSession.cs`. Serialize terminal decisions, enforce the deadline without a client, settle the summary once and cancel pending controls on End.
- [X] T011 Add negotiated lifecycle and read-only summary routes and typed transport in `agentizr/src/CasCap.AgentRuntime.Contracts/V1/Constants/AgentRuntimeRoutes.cs`, `agentizr/src/CasCap.AgentRuntime.Client/Abstractions/IAgentRuntimeClient.cs` and `agentizr/src/CasCap.AgentRuntime.Client/AgentRuntimeClient.cs`. Implement scoped summary reads in `agentizr/src/CasCap.Backend/Controllers/RealtimeCallsController.cs` and `agentizr/src/CasCap.Backend/Services/RealtimeCallService.cs`. Preserve existing callers and expose pending, rejected and unsupported outcomes distinctly.
- [X] T012 Create `src/CasCap.App.Maui/Services/LessonClock.cs`, link its source into `src/CasCap.App.Maui.Tests/CasCap.App.Maui.Tests.csproj` and bind its lifetime to `src/CasCap.App.Maui/Services/TutorCallService.cs` via `src/CasCap.App.Maui/MauiProgram.cs`. Apply [data-model.md](data-model.md#records-and-ownership): `Client call.Generation`, `Client call.first connected monotonic instant`, `Client call.deadline anchor`, `Client call.connection state`, `Client call.manual mute and confirmation`, `Client call.external sound`, `Client call.input speaking`, `Client call.output playing`, `Client call.last periodic and countdown cue indices`.
- [X] T013 First replay synthetic bridge events against production event handling in `src/CasCap.App.Maui.Tests/Tests/Unit/MediaBridgeTests.cs` and `tests/call-media.test.cjs` including stale generations and reordered playback stops. Forward events from `src/CasCap.App.Maui/Resources/Raw/wwwroot/index.html` through `src/CasCap.App.Maui/Models/CallPageJsonContext.cs` to `src/CasCap.App.Maui/Pages/ConversationPage.xaml.cs`. Hold outgoing tracks until confirmed setup and invalidate stale callbacks on local teardown.

Agentizr foundation: `706e4b2` (T004-T011). Offline checks cover 54 backend, 26 HTTP and
7 store cases, plus 4 client clock and 22 JavaScript bridge cases. These checks do not establish
live provider behaviour or physical device audio quality.

**Checkpoint**: The shared contracts, controllable clocks and authenticated call ownership are
available in Debug. Keep the new mode disabled outside development until the release gates pass.

## Phase 3: User Story 1 - Practise without a preset ending (P1, MVP)

**Goal**: Support uninterrupted practice, quiet periodic cues and deliberate mute without grading interruptions (FR-001 to FR-003, FR-008 to FR-010, FR-012).

**Independent test**: With a longer mandatory allowance, compare eleven minutes of synthetic
practice with and without documents. Expect cues at minutes five and ten. A 20-second mute
and reconnect must not add speech, grades or transcript turns. Repeat with mute confirmation lost.

### Tests for User Story 1

- [X] T014 [P] [US1] Replace shorter-document-limit expectations and cover identical policy for two agents with and without documents in `agentizr/src/CasCap.Backend.Tests/Tests/Unit/RealtimeKnowledgeTests.cs` and `agentizr/src/CasCap.Backend.Tests/Tests/Unit/DocumentKnowledgeTests.cs`. Preserve access and withdrawal cases.
- [X] T015 [P] [US1] Cover ordered mute, unmute and reconnect, duplicate or lost confirmations, speech races, replay exclusion and tool continuations with retention on and off in `agentizr/src/CasCap.Backend.Tests/Tests/Unit/RealtimeCallTests.cs`.
- [X] T016 [P] [US1] Cover SC-001, route-loss commands from SC-005 and mute and reconnect from SC-006 in `src/CasCap.App.Maui.Tests/Tests/Unit/ActiveLessonTests.cs` and `tests/call-media.test.cjs`, including cue collisions, stale callbacks, retained mute and retry without reopening capture.

### Implementation for User Story 1

- [X] T017 [US1] Remove the document-only setting and validation in `agentizr/src/CasCap.Backend/Models/_DocumentKnowledgeConfig.cs`, its propagation in `agentizr/src/CasCap.Backend/Services/RealtimeKnowledgeSessionFactory.cs` and `agentizr/src/CasCap.Backend/Services/RealtimeKnowledgeSession.cs`, and the duration minimum in `agentizr/src/CasCap.Backend/Services/RealtimeCallService.cs`. Remove obsolete configuration examples from `agentizr/src/CasCap.Backend/README.md` and `agentizr/docs/document-rag-lifecycle.md`.
- [X] T018 [US1] Implement authenticated policy preview, creation negotiation and ordered controls in `agentizr/src/CasCap.Backend/Controllers/RealtimeCallsController.cs` and `agentizr/src/CasCap.Backend/Services/RealtimeCallService.cs`. Revalidate the preview at creation; distinguish stale policy, foreign calls and unsupported clients.
- [X] T019 [US1] In `agentizr/src/CasCap.Backend/Services/RealtimeSessionConfiguration.cs` and `agentizr/src/CasCap.Backend/Services/RealtimeCallSession.cs`, gate automatic turns only for negotiated calls. Correlate private system items outside the retention branch, preserve current playback, suppress incomplete input and prevent duplicate replies, replay, tool calls and grading from controls.
- [X] T020 [US1] Implement ordered interruption reporting in `src/CasCap.App.Maui/Services/TutorCallService.cs` and owner reconciliation in `agentizr/src/CasCap.Backend/Services/RealtimeCallSession.cs`. Preserve separate mute and outage intervals. Enforce FR-010 for unknown versus rejected delivery, retry and explicit unmute. Keep End independent.
- [X] T021 [US1] Implement elapsed-time and periodic cue selection in `src/CasCap.App.Maui/Services/LessonClock.cs`. Preserve cue history across reconnect and page changes. Skip missed intervals and cancel scheduled work at teardown.
- [X] T022 [US1] Provide distinct quiet tones and route-loss events through `src/CasCap.App.Maui/Services/ILessonAudio.cs`, `src/CasCap.App.Maui/Platforms/Android/LessonAudio.cs` and `src/CasCap.App.Maui/Platforms/Windows/LessonAudio.cs`. Register each in its platform bootstrap. Apply FR-008 in `src/CasCap.App.Maui/Services/TutorCallService.cs` and `src/CasCap.App.Maui/Resources/Raw/wwwroot/index.html`, including stopping tutor audio, vibration, accessible status and explicit restoration without unmuting.
- [X] T023 [US1] Present the pre-call limit and reason, elapsed and remaining time, visible periodic cues and mute retry status in `src/CasCap.App.Maui/Pages/ConversationPage.xaml` and `src/CasCap.App.Maui/Pages/ConversationPage.xaml.cs`. Preserve responsive controls and block capture on stale or unconfirmed setup.
- [X] T024 [US1] Unify notification and page commands in `src/CasCap.App.Maui/Platforms/Android/LessonForegroundService.cs` and `src/CasCap.App.Maui/Platforms/Android/ConversationPage.Android.cs`. Keep cues and cancellation active while locked without depending on page ticks.

Agentizr `4fec4c7` and `8b5360d` implement the runtime side. The development client uses the
sibling runtime contracts; Release pins stay unchanged through convergence. Platform callbacks
monitor output changes, while the WebRTC bridge plays tones on the same output as tutor audio.
Synthetic checks cannot verify audible levels, locked-device timing or speaker spill during
physical route changes. Keep rollout gated on provider and device evidence.

**Checkpoint**: Demonstrate SC-001, mute and reconnect continuity, and the document part of
SC-008. This is a development milestone, not approval to release without the other P1 stories.

## Phase 4: User Story 2 - Avoid leaving a silent call open (P1)

**Goal**: Ask once after quiet and close an unattended call without treating noise as an answer (FR-004, FR-006, FR-008, FR-010).

**Independent test**: With a synthetic connected call, distinguish 59, 60, 89 and 90 seconds.
Noise at 89 seconds cancels the old stop; app echo does not. No inactivity stop while muted.

### Tests for User Story 2

- [X] T025 [P] [US2] Cover SC-002 in `src/CasCap.App.Maui.Tests/Tests/Unit/QuietPeriodTests.cs` and `tests/call-media.test.cjs`, including sustained background sound, coughs, playback, post-cancellation input, prompt cancellation, 120 seconds muted and overlapping mute and outage.
- [X] T026 [P] [US2] Cover negotiated inactivity End, legacy End, duplicate requests, pending remote completion and mandatory deadline precedence in `agentizr/src/CasCap.App.Server.Tests/Tests/Integration/RealtimeCallProtocolTests.cs`.

### Implementation for User Story 2

- [X] T027 [US2] Add the negotiated inactivity reason to `agentizr/src/CasCap.AgentRuntime.Contracts/V1/RealtimeCallEndReason.cs` and propagate it through `agentizr/src/CasCap.AgentRuntime.Client/AgentRuntimeClient.cs`, `agentizr/src/CasCap.Backend/Controllers/RealtimeCallsController.cs`, `agentizr/src/CasCap.Backend/Services/RealtimeCallService.cs` and `agentizr/src/CasCap.Backend/Services/RealtimeCallRegistry.cs`. Return pending rather than an invented final reason across replicas.
- [X] T028 [US2] Separate external sound activity from conversational speech in `src/CasCap.App.Maui/Resources/Raw/wwwroot/index.html`. Reuse existing microphone messages and echo-controlled input independent of diagnostics; exclude local notices without suppressing genuine concurrent sound or changing Resume timing.
- [X] T029 [US2] Implement FR-004 in `src/CasCap.App.Maui/Services/LessonClock.cs` using [data-model.md](data-model.md#records-and-ownership): `Quiet period.Call generation`, `Quiet period.quiet start`, `Quiet period.prompt delivered`. Invalidate old callbacks on input, playback, mute, loss and End; begin afresh only when eligible.
- [X] T030 [US2] Use local speech through `src/CasCap.App.Maui/Services/ILessonAudio.cs` (MAUI text-to-speech on Android, Windows synthesis with WebView playback). Pair with accessible visible text in `src/CasCap.App.Maui/Pages/ConversationPage.xaml` and cancel on resumed activity.
- [X] T031 [US2] Connect quiet expiry to immediate local hang-up and bounded summary reconciliation in `src/CasCap.App.Maui/Services/TutorCallService.cs` and `src/CasCap.App.Maui/Pages/ConversationPage.xaml.cs`. Distinguish inactivity, expiry, explicit End, connection loss and unconfirmed status.

Debug evidence: Agentizr `a6a0095` passed 30 runtime, 27 HTTP and 8 local store tests.
Tutorizr passed 13 clock/control and 26 bridge tests; Windows and Android built cleanly.
Synthetic samples start after echo cancellation. Exercise prompt interruption and end feedback
first in Windows MAUI, then check real speaker echo and locked-screen audio on Android.

**Checkpoint**: SC-002 and the inactivity part of SC-004 are observable without waiting for a provider limit.

## Phase 5: User Story 3 - Understand a required stop (P1)

**Goal**: Explain a real limit, provide a quiet countdown and offer an intentional break with eligible continuation (FR-002, FR-005 to FR-009, FR-011, FR-013).

**Independent test**: Use a twelve-minute cap and a retained synthetic exercise. Expect the
nine FR-005 cues, one silent tutor notice and a hard stop. Compare Finish, eligible Continue
and unavailable context. Verify a new call clock and the SC-007 time-away examples.

### Tests for User Story 3

- [X] T032 [P] [US3] Cover preview and Resume eligibility, consent mismatch, changed deadlines, expired access and explicit continuation in `agentizr/src/CasCap.App.Server.Tests/Tests/Integration/RealtimeCallProtocolTests.cs` and the store, session and client cases below.
- [X] T033 [P] [US3] Replace age-expiry expectations with SC-007 and SC-008 retention cases in `agentizr/src/CasCap.App.Server.Tests/Tests/Integration/RealtimeConversationStoreTests.cs` and `agentizr/src/CasCap.Backend.Tests/Tests/Unit/RealtimeConversationTests.cs`. Keep bounded replay and revoked-access coverage.
- [X] T034 [P] [US3] Cover one private final-minute notice, missing acknowledgement, no generated turn, hard expiry during speech and simultaneous inactivity in `agentizr/src/CasCap.Backend.Tests/Tests/Unit/RealtimeCallTests.cs` and the client clock tests.
- [X] T035 [P] [US3] Cover SC-003 and SC-004 in `src/CasCap.App.Maui.Tests/Tests/Unit/MandatoryStopTests.cs` and `tests/call-media.test.cjs`: short initial allowances, tone identities, all cue boundaries, overlap, reconnect mid-countdown, delayed setup, conservative closure without learner End, pending timeout, revoked eligibility and no automatic restart.

### Implementation for User Story 3

- [X] T036 [US3] Replace age-based rejection, expiry refresh and purge in `agentizr/src/CasCap.Backend/Services/RealtimeConversation.cs`, `agentizr/src/CasCap.Backend/Services/RealtimeConversationLease.cs`, `agentizr/src/CasCap.Backend/Services/RealtimeConversationStore.cs` and `agentizr/src/CasCap.Backend/Services/RealtimeCallRegistry.cs`. Preserve independent lease and summary cleanup. Apply [data-model.md](data-model.md#records-and-ownership): `Retained conversation.Existing scoped reference`, `Retained conversation.optional last conversational speech end UTC`, `Retained conversation.previous call end UTC`.
- [X] T037 [US3] Add the eligibility request in `agentizr/src/CasCap.AgentRuntime.Contracts/V1/RealtimeResumeCheckRequest.cs`, route in `agentizr/src/CasCap.AgentRuntime.Contracts/V1/Constants/AgentRuntimeRoutes.cs` and typed method in `agentizr/src/CasCap.AgentRuntime.Client/Abstractions/IAgentRuntimeClient.cs` and `agentizr/src/CasCap.AgentRuntime.Client/AgentRuntimeClient.cs`. Expose the retention lifetime independently of lifecycle negotiation.
- [X] T038 [US3] Implement non-mutating eligibility checks and revalidate caller, consent, definition and document policy at creation in `agentizr/src/CasCap.Backend/Controllers/RealtimeCallsController.cs` and `agentizr/src/CasCap.Backend/Services/RealtimeCallService.cs`. Reject stale consent without denying ordinary non-retained calls.
- [X] T039 [US3] Record conversational speech boundaries and call end for retained calls in `agentizr/src/CasCap.Backend/Services/RealtimeCallSession.cs` and `agentizr/src/CasCap.Backend/Services/RealtimeConversationLease.cs`. Snapshot prior times before Resume, derive the private gap per FR-011 and exclude noise, notices and replay. Keep New independent.
- [X] T040 [US3] Schedule `endingSoon` in `agentizr/src/CasCap.Backend/Services/RealtimeCallSession.cs` from the authoritative deadline. Handle short allowances and duplicate events without triggering speech or delaying expiry for acknowledgement.
- [X] T041 [US3] Replace the old retention promise and preference in `src/CasCap.App.Maui/Pages/SettingsPage.xaml` and `src/CasCap.App.Maui/Services/VoiceCallPreferences.cs`. Require fresh accessible disclosure and opt-in, not silent reuse of an old preference.
- [X] T042 [US3] Implement FR-005 countdown timing and collision priorities in `src/CasCap.App.Maui/Services/LessonClock.cs`. Use the remaining allowance after setup, skip missed cues and never extend the deadline. Use the local quiet beep, not a spoken expiry message.
- [X] T043 [US3] Integrate the read-only deadline summary path, Resume eligibility, stale-policy refresh and new-call consent in `src/CasCap.App.Maui/Services/TutorCallService.cs`. Recheck before connecting, reset the elapsed clock for a new call and never substitute New when continuation is denied.
- [X] T044 [US3] Present the visible countdown, mandatory break, Finish and eligible Continue or explained New in `src/CasCap.App.Maui/Pages/ConversationPage.xaml` and `src/CasCap.App.Maui/Pages/ConversationPage.xaml.cs`. Keep the microphone closed without a deliberate choice and prevent automatic rollover.

Offline Debug evidence: Agentizr `a1b3788` passed 68 runtime, 31 HTTP and 15 local store
checks. Tutorizr passed 23 timing and control tests and 26 bridge tests. Both Windows and
Android built without warnings. The 12-minute trace verifies the nine scheduled cues,
not actual audibility. Live provider events and interactive continuation remain rollout gates.

**Checkpoint**: SC-003, SC-004 and the Resume portions of SC-006 through SC-008 are covered.
The new mode remains gated until provider and device evidence is reviewed.

## Phase 6: Polish and cross-cutting concerns

- [X] T045 [P] Align `agentizr/docs/realtime-conversations.md` and `agentizr/docs/document-rag-lifecycle.md` with the revised access, retention, lifecycle and deadline contracts. Document removal of existing document duration settings and safe cleanup-worker sequencing.
- [X] T046 [P] Update `README.md` and `docs/architecture.md` with the consent, timer, mute, recovery and mandatory break boundaries. Keep existing diagrams consistent and distinguish this feature from #46 and #56.
- [X] T047 Finalize selectors in `specs/002-lesson-duration/quickstart.md` and with approval run the clock, bridge, simulated provider and protocol matrix. Require nonzero selected cases and record remaining gaps.
- [X] T048 Prepare the versioned tutor draft in accordance with `specs/002-lesson-duration/contracts/lesson-lifecycle.md` for operator review: mandatory-only policy, silent interruptions, wait after mute, no new exercise in the final minute and no fresh introduction on Continue. Check version-bound Resume impact before switching.

See [offline results and Windows observations](quickstart.md#offline-debug-evidence---2026-12-21).
The operator has a local review draft, not a published definition. Switching versions makes
existing saved conversations ineligible for Resume. Verify the actual provider and service
ceilings, notify affected learners and obtain separate approval before switching.

- [X] T049 With approval verify additive schema upgrade, both stores, mixed clients and stale consent rejection against `agentizr/src/CasCap.App.Server.Tests/Tests/Integration/PostgresRealtimeCallStoreTests.cs` and `agentizr/src/CasCap.App.Server.Tests/Tests/Integration/RealtimeConversationStoreTests.cs`.
- [X] T050 Rehearse rollback on approved isolated fixtures per `specs/002-lesson-duration/plan.md`: disable negotiation, drain calls, restore the reviewed definition and prove older cleanup cannot delete retained text. See the [definition-only rollback boundary](quickstart.md#isolated-upgrade-and-rollback---2026-12-21).
- [ ] T051 **Partial; remaining checks deferred.** See the [provider evidence decision](quickstart.md#provider-evidence-decision). Verify outstanding turn ordering, silent acknowledgements, wrap-up and tool continuation on an approved isolated provider before activation. Record redacted outcomes only.
- [X] T052 Verify matching Debug project references and, with approval, confirm the Kubernetes Debug runtime revision and health on every replica. Verify no old age-based cleanup worker remains before the switch. Record [Debug alignment](quickstart.md#debug-alignment) and keep new behaviour gated pending acceptance.
- [X] T053 Build Debug for both targets and record [Windows Debug outcomes](quickstart.md#windows-debug-evidence---2026-12-21). Screen-reader consent, route loss and microphone release are documented Debug exceptions, not passes.
- [X] T054 Record [physical Android Debug outcomes](quickstart.md#debug-acceptance---2026-12-21), including locked headset and speaker checks, tone recognition, noise handling, echo, vibration, notification controls and microphone release.
- [X] T055 Reconcile [SC-001 through SC-008](quickstart.md#debug-acceptance---2026-12-21) by evidence type and child issue. Report unrun checks explicitly. Do not activate on missing evidence.

## Dependencies and execution order

```text
Setup -> Foundation -> US1 (active lessons) -> US2 (quiet calls) -> US3 (required stops) -> Final review
```

- Complete T001 before coding, then T002 and T003. Complete T004-T013 before story work.
- After T003 and before T006, simulate silent items, ambiguous acknowledgement and turn
  ordering with the T003 fixture. With separate approval check provider feasibility per
  `specs/002-lesson-duration/plan.md` before T019. Without approval continue offline only.
- US1 supplies the controls and cue path. Integrate US2 terminal handling before US3.
  Use synthetic terminal events to exercise each story independently.
- Within each phase write the listed cases first, then work in ID order unless independent.
  If developing US2 and US3 concurrently, serialize edits to shared tests, runtime files,
  coordinator, audio and page. Merge US2 end handling before integrated expiry checks.
- Both later stories precede T045-T055. Use Debug throughout acceptance. Keep live checks
  subject to approval and defer all releases, including NuGet, until after convergence.

### Delivery issues

| Issue | Primary tasks | Review outcome |
| --- | --- | --- |
| [#64](https://github.com/f2calv/tutorizr/issues/64) | T009, T014, T017-T018, T033, T036-T038, T041 | Real limits and fresh consent |
| [#65](https://github.com/f2calv/tutorizr/issues/65) | T012-T013, T016, T021-T024 | Cues, route safety and elapsed time |
| [#66](https://github.com/f2calv/tutorizr/issues/66) | T025-T031 | Quiet calls close safely |
| [#67](https://github.com/f2calv/tutorizr/issues/67) | T015-T016, T019-T020, T039 | Exercise continuity and safe mute |
| [#68](https://github.com/f2calv/tutorizr/issues/68) | T032, T034-T035, T040, T042-T044 | Required break and deliberate continuation |

Shared prerequisites and release checks belong to #28. These are review groups, not a second
execution order. Runtime changes remain in Agentizr #37.

## Parallel examples

- **US1**: T014 document policies, T015 provider ordering and T016 client cues use separate fixtures.
- **US2**: T025 quiet-clock cases and T026 end-protocol cases can proceed together.
- **US3**: T032 protocol, T033 retention, T034 tutor notices and T035 client countdown are independent.

## Implementation strategy

Demonstrate US1 first with Debug source references and a simulated provider. Add US2 and US3
as independent increments on that baseline. Keep Agentizr changes in its own repository and
link both reviews. Finish the controlled checks before any approved rollout. A missing approval
or unavailable device is a recorded gap, not a completed task.

## Phase 7: Convergence

The operator accepted Debug dogfooding with exceptions. These checks remain before wider rollout.

- [ ] T056 Complete T051 on a separately approved isolated provider. Verify turn ordering, silent acknowledgements with and without retention, speech-gap timing, final-minute wrap-up and tool continuation. Record redacted results in `quickstart.md` per SC-006 and SC-007 (partial).
- [ ] T057 Close the T053 Windows exceptions: verify screen-reader disclosure before opt-in, headset removal without speaker spill or automatic restoration, and microphone release on end. Record device outcomes in `quickstart.md` per FR-006, FR-008 and FR-013 (partial).
