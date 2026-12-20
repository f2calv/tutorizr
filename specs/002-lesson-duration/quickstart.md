# Validate active lessons

This is a post-implementation guide, not a test report. Start with the
[contract](contracts/lesson-lifecycle.md) and [clock rules](data-model.md). Obtain approval
before running tests. Provider calls require separate approval, a test account and a cost
ceiling. Do not change a live tutor or save real learner audio or transcripts.

## Prepare

Use Windows PowerShell 7, .NET 11, matching MAUI Android and Windows workloads, Android SDK,
JDK and a supported Windows target. Use the released client containing the new contract for
Release. For local Debug use the configured sibling source references. From the Tutorizr root:

```powershell
dotnet --version
dotnet workload list
$app = '.\src\CasCap.App.Maui\CasCap.App.Maui.csproj'
dotnet restore $app -p:Configuration=Release
```

## Controlled checks

After the proposed client test project exists, run from Tutorizr:

```powershell
dotnet test --project .\src\CasCap.App.Maui.Tests --configuration Release
```

From the Agentizr root, after adding cases to the existing suites:

```powershell
dotnet test --project .\src\CasCap.Backend.Tests --configuration Release --filter-class '*RealtimeCallTests' '*RealtimeKnowledgeTests'
dotnet test --project .\src\CasCap.App.Server.Tests --configuration Release --filter-class '*RealtimeCallProtocolTests'
```

With the approved disposable PostgreSQL fixture available, also run:

```powershell
dotnet test --project .\src\CasCap.App.Server.Tests --configuration Release --filter-class '*RealtimeConversationStoreTests' '*PostgresRealtimeCallStoreTests'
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
non-delivery. Neither duplicates the update or enables input. Only confirmed explicit Unmute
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
dotnet build $app -c Release -f net11.0-android -p:TargetFrameworks=net11.0-android
dotnet build $app -c Release -f net11.0-windows10.0.19041.0 -p:TargetFrameworks=net11.0-windows10.0.19041.0
dotnet run --project $app -c Debug -f net11.0-windows10.0.19041.0 --launch-profile 'Windows Machine'
```

```powershell
dotnet build $app -c Debug -f net11.0-android -t:Run
```

1. Check visible and screen-reader consent wording: saved text, not audio, without automatic
   expiry. An old 24-hour preference is not consent. Select a reviewed test tutor.
   Before New or Resume verify the earliest limit, reason,
   microphone state and explicit connection explanation. Check elapsed versus remaining time.
2. With approved calls, repeat the matrix on Windows and physical Android. For SC-005 lock
   Android, use a headset and then the speaker. Identify each sound without looking. Confirm
   no echo-triggered answer, no interruption of playback and matching accessible text on return.
3. Mute via notification and page during speech. Verify no microphone submission and no new
   turn until unmuted learner speech. End during a pending notice. Confirm capture releases.
4. Verify the selected provider accepts the silent items with and without retention. Check
   acknowledgement counts, speech and tool outcomes without exporting conversation content.

Report simulated, Windows, physical Android and provider observations separately against
SC-001 through SC-008. Record build, scenario, expected and observed timing, result and
remaining gaps. Mark unavailable checks **not run**; builds alone do not establish acceptance.
