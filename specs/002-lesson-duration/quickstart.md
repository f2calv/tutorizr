# Validate active lessons

Start with the
[contract](contracts/lesson-lifecycle.md) and [clock rules](data-model.md). Obtain approval
before running tests. Provider calls require separate approval, a test account and a cost
ceiling. Do not change a live tutor or save real learner audio or transcripts.

## Prepare

Use Windows PowerShell 7, .NET 11, matching MAUI Android and Windows workloads, Android SDK,
JDK and a supported Windows target. Use Debug with the sibling Agentizr checkout for all
feature validation. No local package feed or NuGet publication is needed. From the Tutorizr root:

```powershell
dotnet --version
dotnet workload list
$app = '.\src\CasCap.App.Maui\CasCap.App.Maui.csproj'
dotnet restore $app -p:Configuration=Debug
```

## Debug alignment

On 2026-12-21, MSBuild evaluation at Tutorizr `9ac413a` and Agentizr `3c598bb` confirmed
that Windows and Android Debug reference the sibling client project. That client and the
Tutorizr server reference the contracts project. This verifies dependency selection only.

Read-only Kubernetes verification on 2026-12-21 found both Debug replicas ready, with
zero restarts and the application synced and healthy. Both ran the same image
(`sha256:c7cf7c61c8733119470f6ab3704e0fec0985a26a7e0737ae4b408b99965d9c38`).
Its OCI revision `a1b3788` contains the lifecycle contract without the old voice purge.
No separate cleanup workload was present in the runtime namespace.

The deployed revision matches the local client and contracts, not the entire local
backend. It lacks the optional server VAD silence interval, which the test tutor does
not use. Recheck alignment before changing turn detection or switching environments.

## Controlled checks

Exercise the production coordinator with injected time, not real waits. Replay synthetic
bridge messages including duplicates, reordered stops, route changes and stale call generations.
Observe requested capture, playback, vibration, tone identity, screen state and outbound controls.
Use the same decision path as page and notification controls. A recorded command is not proof
of physical playback or microphone release.

| Evidence | What it establishes | What it cannot establish |
| --- | --- | --- |
| Offline clock and bridge | Exact boundaries, state changes and command counts | Physical sound, noise floor or capture |
| Simulated provider and real store fixtures | Ordering, failure handling, isolation, cleanup and rollback | Deployed provider support |
| Approved isolated provider | Silent item support, speech timestamps and tool ordering | Device routing or audibility |
| Physical Android and Windows | Recognition, routing, consent, lock behaviour where applicable | Exhaustive race coverage |

Inject activity just below, at and above the measured floor; only above counts. Separately
replay echo alone and external sound over echo. Disconnect the route during playback and
during manual mute. Expect immediate silence, capture off, notification and vibration request
where supported. Verify no automatic fallback, independent restoration and Unmute, no catch-up
and the same deadline even if the route never returns.

Compare zero transit with delayed setup and early local media closure. Assert no learner End
request on local deadline, bounded pending reads, the FR-006 notice on timeout and the
authoritative expiry reason when available. Reject foreign reads and ignore stale results.

From Tutorizr, use the local Debug graph for the offline clock, controls and WebRTC bridge:

```powershell
dotnet test --project .\src\CasCap.App.Maui.Tests --configuration Debug
node --test .\tests\call-media.test.cjs
```

From the Agentizr root, use the simulated provider and HTTP fixtures. Set the Key Vault
skip sentinel for the protocol test process only: host configuration loads before the
fake provider is registered. Without it a local vault placeholder can fail URI parsing.

```powershell
dotnet test --project .\src\CasCap.Backend.Tests --configuration Debug --filter-class `
  CasCap.Tests.Unit.RealtimeCallTests CasCap.Tests.Unit.RealtimeConversationTests `
  CasCap.Tests.Unit.RealtimeKnowledgeTests CasCap.Tests.Unit.DocumentKnowledgeTests
dotnet test --project .\src\CasCap.App.Server.Tests --configuration Debug `
  --environment AppConfig__KeyVaultName=skip --filter-class CasCap.IntegrationTests.RealtimeCallProtocolTests
```

With the approved disposable PostgreSQL fixture available, also run:

```powershell
dotnet test --project .\src\CasCap.App.Server.Tests --configuration Debug --filter-class `
  CasCap.Tests.Integration.RealtimeConversationStoreTests CasCap.Tests.Integration.PostgresRealtimeCallStoreTests
```

Require nonzero matching cases and inspect the new scenarios, not just the exit code.
Use a fake clock and recorded synthetic event sequences, not a live provider. Advance just
before, at and after each boundary. Assert these outcomes:

| Scenario | Expected evidence |
| --- | --- |
| SC-001: active for eleven minutes, sufficiently long allowance | Beeps only at 05:00 and 10:00; no cutoff, lost speech or extra response |
| SC-002: continuous quiet | No prompt at 59s, one at 60s, open at 89s, microphone closed at 90s |
| SC-002: separately speak, cough, mute or disconnect at 89s | Old stop cancelled; sustained TV noise prevents inactivity. App audio and echo do not. No check during 120s muted. Noise alone never changes Resume timing |
| SC-003: twelve-minute cap | Visible countdown, nine quiet beeps at the FR-005 thresholds, one silent tutor notice at 11:00, no spoken expiry warning or new exercise, stop at 12:00. Repeat with a short allowance, coincident cues and reconnect mid-countdown; no catch-up or duplicates |
| SC-004: End, inactivity, mandatory expiry, loss | Correct screen and summary, no late sounds or automatic capture. Mandatory expiry wins simultaneous inactivity |
| SC-006: mute during tutor speech, unmute after 20s, reconnect, Resume | Current audio finishes; four distinct silent updates, 20000 ms mute, no unsolicited teaching, transcript entry or scoring |
| SC-007: speech ends 10:00, prompt 10:01, end 10:01:30, Resume 10:05 | 300000 ms away, or 210000 ms without speech timing. New has no gap or replay |
| SC-008: two agents with and without documents, both stores | Equal deadlines past ten minutes. Resume succeeds just before and at 24 hours and seven days later after cleanup and restart. Revoked permissions still block replay |

Withhold mute confirmation on an otherwise healthy call. Expect continued playback,
microphone off and a visible notice. Retry after a lost acknowledgement and after confirmed
non-delivery. Unknown delivery must produce zero reinjections, even across replicas.
Proven rejection permits retry of the original item. Neither path enables input. Only confirmed explicit Unmute
restores capture. End remains immediate.

At expiry leave the screen untouched, then try Finish: neither opens the microphone.
In separate runs check that Continue opens exactly one new call without an introduction,
and that missing or revoked context offers New with an explanation instead of resuming.

Repeat with retention off, deleted or foreign context, changed definition, duplicate controls,
late acknowledgements, failed delivery, simultaneous speech, tool results, another replica
and both client generations. Verify no cross-call updates, unsafe fallback or duplicate turns.
Confirm inactive controls cannot extend a mandatory deadline.

## Device evidence

From Tutorizr, build both targets and launch Windows with the existing Debug profile after
restoring its sibling dependencies. For Android select a single approved device first.

```powershell
dotnet build $app -c Debug -f net11.0-android -p:TargetFrameworks=net11.0-android
dotnet build $app -c Debug -f net11.0-windows10.0.19041.0 -p:TargetFrameworks=net11.0-windows10.0.19041.0
dotnet run --project $app -c Debug -f net11.0-windows10.0.19041.0 --launch-profile 'Windows Machine'
```

```powershell
dotnet build $app -c Debug -f net11.0-android -t:Run
```

1. Check visible and screen-reader consent wording: saved text, not audio, without automatic
   expiry. An old 24-hour preference is not consent. Select a reviewed test tutor.
   Before New or Resume verify the earliest limit, reason,
   microphone state and explicit connection explanation. Check elapsed versus remaining time.
2. With approved calls, run the matrix on physical Android. Windows runs are optional for debugging. For SC-005 lock
   Android, use a headset and then the speaker. Identify each sound without looking. Confirm
   no echo-triggered answer, no interruption of playback and matching accessible text on return.
   Unplug the headset during speech. Check for speaker spill, vibration where supported,
   accessible route notice and explicit playback restoration with capture still off.
3. Mute via notification and page during speech. Verify no microphone submission and no new
   turn until unmuted learner speech. End during a pending notice. Confirm capture releases.
4. In the separate [provider follow-up](#provider-evidence-decision), verify the selected
   provider accepts the silent items with and without retention. Check
   acknowledgement counts, speech and tool outcomes without exporting conversation content.

Report simulated, Windows, physical Android and provider observations separately against
SC-001 through SC-008. Record build, scenario, expected and observed timing, result and
remaining gaps. Mark unavailable checks **not run**; builds alone do not establish acceptance.

## Offline Debug evidence - 2026-12-21

Tutorizr `23d2ecd` and Agentizr `cda77b9`: 23 clock/control, 28 media bridge,
109 backend and 31 HTTP cases passed (191 total, zero failed or skipped on the final runs).
The initial HTTP run failed 25 cases during host bootstrap; all 31 passed with the
test-only sentinel above. These counts cover the selected suites, not proof of every
acceptance scenario. No database, rollback, live provider or physical device check was
part of this run. Repeat Release validation only with the matching published client.

## Isolated upgrade and rollback - 2026-12-21

The two store suites and HTTP protocol suite passed 49 Debug cases with zero failures or
skips on disposable PostgreSQL 18 with pgvector and a simulated provider. This run overlaps
the offline HTTP results above.

- Upgraded from `RealtimeToolActivity` with an active call. A pre-upgrade row and an
  older writer's post-upgrade insert both remained endable with null controls and revision
  zero. Tested control ownership in memory and on PostgreSQL.
- Non-retaining legacy offers worked with negotiation enabled and disabled. A current
  preview with 24-hour consent and a formerly valid preview after rollback both returned
  HTTP 409 without contacting the provider.
- Restored the original synthetic definition pointer and settled the in-flight negotiated
  record under its original owner. The restored version could not resume incompatible
  context. After seven simulated days, maintenance removed the ended call summary but
  preserved the exact saved text for replay after reactivating the matching definition.

**Rollback boundary:** restore the definition, not the old runtime or schema. The fixture
excluded all old purge workers. The saved row still matched their age and key filter;
there is no database fence against restarting them. Verify every such worker is stopped
before enabling non-expiring retention and keep it stopped throughout rollback.

## Windows Debug evidence - 2026-12-21

The operator accepted the exercised scenarios using a three-minute test tutor. These are
reported outcomes, not instrumented timings or Release sign-off. No learner content is included.

| Scenario | Observed outcome | Disposition |
| --- | --- | --- |
| T01-T02: feedback, interruption and mute | Basic practice, correction and mute accepted on retest. A two-second hesitation can still trigger early feedback. Mixed-language hints prompted a definition change; no separate confirmation of the revised wording. | Partial; defer hesitation tuning |
| T03-T04: quiet and noise (SC-002) | Initial speaker prompt clipped and automatic end failed. Operator accepted the 60-second prompt, 90-second end and noise reset on retest. Exact timings and cause not measured. | Passed on retest |
| T05: mandatory stop (SC-003/004) | Nine countdown cues checked, no new exercise in the last minute, hard stop during speech and no automatic restart. | Passed for short cap |
| T06-T07: Continue, End, Resume and New (SC-004/006) | Operator accepted deliberate continuation with fresh timing and the pending exercise, and a fresh start with New. | Passed |
| T08-T09: route loss and retention disabled | Headset removal and the unsaved-call path were skipped. | Not run |
| T10: Windows background | Minimising and switching apps preserved the call and mute choice; End stayed final. | Passed |

Still unverified here: screen-reader consent, physical Android, five-minute reminders,
full provider duration, multi-day Resume, precise speech-gap delivery and cross-replica
behaviour. Do not infer those outcomes from a short Windows call.

## Provider evidence decision

On 2026-12-21 the operator accepted the automated results and observed Windows and Android
behaviour as sufficient for this feature. T051 and T056 describe the same evidence gap.
The isolated live trace was **not run**. This decision does not turn simulated checks into
live results or waive any known failure.

[Agentizr #39](https://github.com/f2calv/agentizr/issues/39) now owns precise event ordering,
silent acknowledgements with and without retention, speech-gap timing, final-minute wrap-up
and tool continuation. This is a non-blocking follow-up requiring separate approval.
It is distinct from [client recovery for missing responses](https://github.com/f2calv/tutorizr/issues/70).

## Debug acceptance - 2026-12-21

Both Debug targets built successfully. The operator accepted physical Android dogfooding
with signed build `1035816` and tutor definition revision `2026-12-21.3`. All six spoken
controls worked, including pausing teaching with Tutor end and returning with Tutor start.
This is not a microphone mute or a break in the call clock. The Commands tab documents
definition behaviour; it adds no client-side command recognition.

Subsequent Android dogfooding with the revised level and correction controls in definition
`2026-12-21.4` was reported as improved. This was qualitative feedback, not a separate
pass for every command or a provider event trace.

Final offline Debug rerun: 23 clock/control, 28 media bridge, 109 backend and 32 HTTP
cases passed (192 total, zero failed or skipped). The HTTP build initially hit a locked
backend assembly and passed when run separately. This rerun supersedes the earlier
offline counts; it does not include a repeat of the database rehearsal.

| Criterion | Delivery issues | Evidence and limits |
| --- | --- | --- |
| SC-001 | #64, #65 | Android practice continued beyond ten minutes (at least eleven), with cues at five and ten. Synthetic clock checks cover cue suppression. |
| SC-002 | #66 | Android quiet, noise and echo handling accepted. Windows prompt and end accepted on retest. Exact 59/60 and 89/90 boundaries and prolonged mute rely on simulation, not device measurements. |
| SC-003 | #65, #68 | Windows short mandatory stop and nine cues accepted. The exact twelve-minute sequence and reconnect behaviour rely on simulation. |
| SC-004 | #67, #68 | Windows end and continuation accepted. Android notification controls and microphone release confirmed. Not every end reason was independently exercised on both devices. |
| SC-005 | #65 | Android locked headset and speaker cues recognised. Headset removal stopped capture without speaker spill; notice and vibration confirmed. No instrumented deadline measurement. |
| SC-006 | #67, #68 | Simulated control and provider checks plus observed mute and continuation. No live trace proving exact durations, ordering, silent acknowledgements or grading neutrality. |
| SC-007 | #67 | Synthetic speech and call-end fallback evidence only. Exact five-minute and three-minute-thirty-second gaps not measured live. |
| SC-008 | #64 | Simulated policy, eligibility and revoked-access checks plus the seven-day database rehearsal above. No paired long live document calls or multi-day device replay. |

## Platform scope

Android is the only release target. Windows is for development and debugging. On 2026-12-21
the operator permanently skipped T057: Windows screen-reader consent, route loss and
independent microphone-release checks were not run and do not gate Android release.
Android requirements are unchanged. No wider
activation, package publication or application release is authorised by this result.
