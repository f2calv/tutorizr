# Call state and timing

Proposed for [active lessons](spec.md). Keep three different clocks: mandatory expiry starts
at the applicable service boundary, elapsed practice starts at media connection, and silence
starts only when both sides are quiet. None is a measure of learner speaking time.

## Records and ownership

| Record | Fields and relationships | Lifetime and invariants |
| --- | --- | --- |
| Policy preview | Tutor version, policy revision, mandatory ceiling in seconds, reason, Resume eligibility | Bound to authenticated caller and selection. Positive finite ceiling; never a requested duration. Refresh on selection or eligibility change. |
| Runtime call | Call ID, tenant, caller, agent version, optional conversation, service start, deadline UTC, reason, owner, state, final summary | One owner. Earliest applicable deadline wins; it never moves later. Preserve existing call expiry and summary cleanup. |
| Client call | Generation, first connected monotonic instant, deadline anchor, connection state, manual mute and confirmation, external sound, input speaking, output playing, last periodic and countdown cue indices | One per call. Reconnect retains generation; End invalidates it. Ignore callbacks for a different generation. |
| Quiet period | Call generation, quiet start, prompt delivered | At most one pending period. Invalidate its scheduled callbacks when replaced. |
| Interruption | Call, sequence, kind, observed time, optional elapsed duration, acknowledgement | One ordered stream per call. Mute and connection loss have independent start times and can overlap. Expire pending controls with the call. |
| Retained conversation | Existing scoped reference plus optional last conversational speech end UTC and previous call end UTC | Opt-in text with no age expiry. Keep bounded replay and current access checks. No audio, event history or new learner records. |

## Transitions

1. **Preview to connecting:** Confirm eligibility, ceiling and reason before media capture.
   A changed policy invalidates the preview. Keep outgoing tracks disabled until setup succeeds.
2. **Connecting to active:** On first media connection set elapsed time to zero. For Resume
   deliver context before accepting the first new learner turn. Never reset a service deadline
   to compensate for setup. Translate the remaining allowance to monotonic time using runtime
   time and conservative request transit; a later correction may shorten but never extend it.
3. **Active:** Track external input sound and tutor playback independently. Either cancels
   quiet immediately. Start silence when both end or at initial connection if quiet. Ignore
   duplicate stops and app cue echo. Only conversational speech updates Resume timing.
4. **Muted:** Stop microphone submission immediately. Cancel silence, keep playback, elapsed
   time and mandatory notices. Finish the current turn; do not initiate another teaching turn.
   A failed mute acknowledgement leaves local mute in force with notice and retry, not
   hang-up. Only confirmed explicit unmute starts a fresh check when connected and quiet.
   Audio route loss additionally stops playback and requires explicit restoration per
   [FR-008](spec.md#functional-requirements). Restoration alone leaves input muted.
5. **Interrupted:** Cancel silence, keep the deadline, mute and cue history. On same-call
   restoration report the gap once, preserving mute. Begin a fresh check only if eligible.
   Existing recovery failure ends the call. Never interpret disconnection as inactivity.
6. **Ending to ended:** Resolve mandatory expiry before inactivity at the same instant.
   Serialize terminal transitions; first settled reason is immutable. Cancel all pending
   sounds and timers and stop media locally. Conservative local closure never assigns a
   terminal reason. Start one bounded [summary reconciliation](contracts/lesson-lifecycle.md#end-and-summary)
   and ignore late events for invalidated generations.
   New always creates an unrelated call. Resume creates a new call only on explicit selection.

## Boundary rules

- Recompute from elapsed time on every wake. A positive multiple of 300 seconds is due once.
  Never replay a backlog on return. Record a cue superseded by a warning as consumed.
- At 60 seconds of uninterrupted quiet ask once. At 90 seconds end unless external sound or tutor playback already
  cancelled the check. An inactivity prompt is not a teaching turn. A pending check at
  89 seconds cannot survive mute, loss or external noise.
- Use the [FR-005 countdown](spec.md#functional-requirements) against the deadline, not
  elapsed practice. Track each due beep independently of the single private tutor notice.
  Display short allowances before starting. On reconnect resume at the actual remaining
  time, skipping missed cues. End wins over all audio; countdown replaces a coincident
  periodic beep and stays quiet under speech. No notice changes either deadline.
- Use UTC across calls, monotonic differences within one call. For Resume subtract the last
  conversational speech end from the new connection time. Fall back to the prior call end
  when speech time is missing. Reject negative intervals and unavailable or foreign context;
  do not invent a zero-length gap. Only retained conversations receive cross-call timestamps.
  Snapshot the prior values before updating them for the new call.
