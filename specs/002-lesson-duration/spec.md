# Feature Specification: Keep practising while the conversation is active

**Feature Branch**: `f2calv/2026-12-updates2`

**Created**: 2026-12-19

**Status**: Draft for review

**Input**: [Lesson duration (#28)](https://github.com/f2calv/tutorizr/issues/28).
The learner wants time cues and protection against forgotten calls instead of choosing a length.
The issue and this specification replace the duration picker with time cues and an inactivity check.

## Clarifications

### Session 2026-12-19

- Q: What happens while muted? → A: Suspend inactivity checks; a silent muted call can stay open.
- Q: When does silence start again? → A: Start fresh on unmute or reconnection.

### Session 2026-12-20

- Q: Which tutor behaviours belong in #28? → A: Silent, timed updates for mute, unmute, reconnect and Resume; defer return greetings.
- Q: Is Mute also Pause? → A: No. Finish the current tutor turn, then wait for learner speech after unmute. Consider connected Pause in [#56](https://github.com/f2calv/tutorizr/issues/56).
- Q: When does time away begin for Resume? → A: At the end of the last conversational speech, or the previous call's end if no speech time is available.

## User Scenarios & Testing

### User Story 1 - Practise without a preset ending (Priority: P1)

I want to keep talking while I have time, even with my phone in my pocket.

**Why this priority**: A preset cutoff can interrupt a useful exercise.

**Independent Test**: Practise for eleven minutes with no mandatory limit in that interval.

**Acceptance Scenarios**:

1. **Given** a normal lesson, **when** I start, **then** I need not select a duration.
2. **Given** ongoing conversation, **when** five and ten minutes pass, **then** I hear a short
   beep each time without losing my turn, and the lesson continues beyond ten minutes.
3. **Given** I am listening rather than speaking, **when** I check the timer, **then** it shows
   elapsed call time, not my speaking time, and any applicable time remaining.
4. **Given** an unanswered exercise, **when** I mute for 20 seconds and unmute, **then**
   the tutor still expects my answer without commenting on the break or grading it.
5. **Given** the tutor is speaking, **when** I mute to block background noise, **then**
   I hear the rest of that turn. Unmuting alone does not start another teaching turn.

### User Story 2 - Avoid leaving a silent call open (Priority: P1)

I want time to think and a chance to respond before an unattended call ends.

**Why this priority**: A forgotten call could keep the microphone open and incur charges.

**Independent Test**: Compare a silent call with one where I answer the inactivity prompt.

**Acceptance Scenarios**:

1. **Given** a quiet microphone and no tutor playback while unmuted, **when** silence reaches 60 seconds, **then** I hear
   "Still there?" once and see an equivalent prompt.
2. **Given** any external sound before 90 seconds, **when** the old deadline passes, **then** practice
   continues and the next silence is measured afresh.
3. **Given** uninterrupted quiet, **when** the original silence reaches 90 seconds, **then** the call ends,
   the microphone closes and the summary explains inactivity, not a connection failure.

### User Story 3 - Understand a required stop (Priority: P1)

I want advance notice of a real limit and control over whether to continue.

**Why this priority**: Some calls cannot continue even if I am still practising.

**Independent Test**: Use a short mandatory limit and observe the final minute and end summary.

**Acceptance Scenarios**:

1. **Given** several required limits, **when** I prepare to start, **then** I see the earliest
   one and why it applies.
2. **Given** an exercise in progress, **when** one minute remains, **then** I hear
   quiet beeps getting closer together and see a countdown. No spoken expiry warning interrupts us.
3. **Given** the limit arrives, **when** the call stops, **then** the screen and summary explain
   the limit and invite me to take a break. I can finish or deliberately start another call.
4. **Given** my conversation is eligible, **when** I choose **Continue lesson**, **then**
   a new call resumes the exercise without another introduction. Otherwise I see why
   continuation is unavailable and can choose **New lesson** instead.

### Edge Cases

- Ending early cancels all pending cues. A time cue cannot answer an inactivity prompt.
- If the initial allowance is a minute or less, show it before starting. Use only the remaining
  countdown cues. Never replay missed beeps after reconnect.
- A countdown beep replaces a coincident five-minute beep. It can sound quietly under speech,
  including "Still there?". Ending the call cancels every remaining cue.
- Reconnecting within a call must not restore time or repeat a delivered cue.
- If I mute or lose the connection at 89 seconds of silence, the old check is cancelled.
  After returning unmuted, the earliest new prompt is 60 seconds later, not one second later.
- If retained context is missing or no longer eligible, do not offer Resume. Never carry
  interruption details into New.

## Requirements

### Functional Requirements

- **FR-001**: Normal lessons must have neither a duration picker nor an arbitrary tutor cutoff.
  The service must enforce the earliest mandatory restriction even if a longer call is requested.
- **FR-002**: Before New or Resume, show any mandatory limit and its reason. During practice,
  show elapsed time since first connection, not speaking time, and the remaining allowance.
  Reconfirm changed limits before transmitting. No speaking-time counter is required.
- **FR-003**: Give a single brief, quiet tone and visible elapsed-time cue every five minutes from
  connection. All beeps must be audible without masking, lowering or pausing tutor speech.
- **FR-004**: While connected and unmuted, measure quiet from connection or when both
  tutor playback and external microphone sound have stopped. Detect external activity above
  the measured noise floor of the active route after echo cancellation. Any detected external noise,
  including a cough or background TV, cancels the current check immediately, even mid-prompt.
  Sustained noise can keep the call active. Noise alone is not an answer or conversational speech.
  At 60 seconds of quiet ask "Still there?" once; at 90 seconds of uninterrupted quiet end
  the connection. App beeps, prompts and their echoes never reset inactivity or trigger a turn.
  Mute or loss of connection cancels the current check, even during a pending prompt.
  Start a fresh quiet period only when connected and unmuted again. Never unmute automatically.
  Mute does not stop elapsed time, five-minute cues, mandatory warnings or required stops.
- **FR-005**: Show seconds remaining throughout the final minute before the actual mandatory
  deadline. Give one quiet beep at 60, 30, 15, 10, 5, 4, 3, 2 and 1 seconds remaining.
  Use a different pitch from the periodic tone. Increase the rate, not the volume.
  No spoken expiry warning. At the start of that minute privately
  inform the tutor to wrap up the current exercise without starting another. Enforce the
  mandatory stop even during an exercise. A mandatory stop takes precedence over inactivity
  if both expire together.
- **FR-006**: On every end, stop microphone use and cancel pending notices. Distinguish inactivity,
  a required limit, a learner ending the call and a connection failure on screen and in the summary.
  Closing local media conservatively is not a learner End. Until the runtime confirms why,
  say "Microphone off. End reason not yet confirmed." Never guess the reason.
- **FR-007**: Offer New and, only where eligible, Resume. Explain any new connection before
  opening the microphone and require an explicit choice. Never chain calls automatically.
  At mandatory expiry offer **Finish lesson** and either **Continue lesson** (eligible
  Resume) or **New lesson** with an explanation. Finish or no action leaves the microphone
  off. The learner chooses the length of the break. Pause cannot extend the deadline.
  If eligibility changes after selection, explain and require a new choice before capture.
- **FR-008**: Preserve elapsed time, mandatory deadlines and delivered notices across a reconnect.
  Support audible cues with Android locked and visible equivalents on Android and Windows.
  On loss of the active audio route or unavailable lesson audio, immediately stop playback
  and mute. Show an accessible notice, vibrate where supported and never switch to speaker
  automatically. Require explicit restoration of playback and separate confirmed Unmute.
  The deadline continues. Keep visible notices current; never replay missed sounds.
- **FR-009**: Tell the tutor privately when I mute, unmute, reconnect within a call or
  explicitly Resume a retained conversation. Include when the change happened and, on
  return, the duration of the mute, connection loss or break between conversations.
  Apply these rules to negotiated calls with or without text retention. Only eligible saved
  calls support Resume. These updates are not learner messages, answers or speech.
  They must not trigger a spoken response, affect scoring or appear in the transcript.
- **FR-010**: Mute stops microphone input only. Let the tutor finish its current turn,
  then wait for learner speech after unmute before starting another teaching turn.
  If local mute succeeds but tutor confirmation fails, stay connected and muted. Show
  "Microphone muted. Tutor not notified yet." only for confirmed non-delivery; otherwise
  show "Microphone muted. Tutor confirmation pending." Offer Retry and End. Retry never
  opens the microphone. Reconcile the original update; resend only after confirmed
  non-delivery. Unknown delivery stays pending. Only an explicit, confirmed Unmute restores input.
  Required time warnings and the fresh inactivity check remain independent of teaching turns.
- **FR-011**: For Resume, measure to the new connection from the end of the last conversational
  speech by either party in the previous call. Ignore automated prompts, warnings and beeps.
  If no speech time is available, use the previous call's end. This interval is for the tutor,
  not part of the new call's elapsed time.
- **FR-012**: Across all agents, using documents must not shorten the call. Remove the
  document-specific duration limit, not document permissions or mandatory service limits.
- **FR-013**: Before opt-in, explain visibly and to screen readers that saved conversation
  text, not audio, has no automatic expiry. Across all agents, elapsed days alone must not
  prevent Resume. Require fresh consent under the new terms. Explain that replay remains
  bounded and access is not guaranteed. Keep ownership, tutor version and document eligibility checks.

### Key Entities

- **Call**: One connected period of practice, including temporary interruptions, with a start,
  any mandatory deadline, delivered notices and a reason for ending.
- **Quiet period**: Connected, unmuted silence, including the time awaiting a reply
  to the inactivity check.
- **Interruption**: A change in availability with a reason, start time and, on return,
  an end time and elapsed duration. Resume starts a new call with retained context;
  reconnect restores the same call.

## Success Criteria

### Measurable Outcomes

- **SC-001**: An active eleven-minute lesson without an earlier mandatory limit continues
  through minute ten with exactly two time cues and no forced restart.
- **SC-002**: In unmuted silence there is no prompt at 59 seconds, one at 60, no early
  stop at 89 and a closed microphone at 90. External sound starting at 89 prevents that stop,
  including a cough or a reply continuing past 90. Prompt echo alone does not.
  During 120 seconds muted with no mandatory stop, there is no inactivity prompt or disconnect.
- **SC-003**: With exactly twelve minutes remaining at connection and zero simulated transit,
  the countdown starts at 11:00. With continuous
  connection all nine FR-005 beeps are audible under clear tutor speech, with no spoken expiry
  warning. Reconnection never duplicates a beep. The call ends at 12:00 with the correct reason.
  No new exercise starts after the notice; an unfinished exercise never delays closure.
  With simulated delay, local capture stops no later than the deadline and the runtime
  settles expiry at the deadline, never as learner End merely because media stopped early.
- **SC-004**: On Android and Windows the learner can identify why practice ended and how to
  continue. In every end scenario there are zero later cues or unsolicited microphone restarts.
- **SC-005**: With Android locked, the learner can distinguish elapsed-time cues, the inactivity
  question and the final-minute warning without looking at the screen.
  Disconnect a headset during speech: no speaker spill, capture or automatic restoration.
  Verify the notice, vibration where available and unchanged deadline.
- **SC-006**: In synthetic examples of all four changes, verify the tutor receives the
  correct change and time, with zero extra transcript turns, spoken acknowledgements or
  grading decisions. A 20-second mute is reported as 20 seconds.
  The separate final-minute notice also creates no extra turn, transcript entry or grade.
  Missing mute confirmation leaves the call connected with input off, a notice and a safe retry.
- **SC-007**: If speech ends at 10:00, a prompt plays at 10:01, the call ends at 10:01:30
  and Resume connects at 10:05, the tutor receives five minutes away. With no speech time
  available the same call times give three minutes and thirty seconds.
- **SC-008**: With a longer mandatory allowance, otherwise identical active calls with and
  without documents pass ten minutes and have the same limit. Eligible saved conversations
  resume at 24 hours and seven days, including after cleanup. Revoked access still blocks replay.

## Assumptions

[Agentizr #37](https://github.com/f2calv/agentizr/issues/37) owns both runtime-wide removals.
Verify mandatory service and provider limits. The ten-minute stop alone does not establish its cause.
Return greetings and recaps based on the length of a break are separate work. This feature
does not add unlimited service, automatic recovery, manual pause or an offline history archive.
Check boundaries immediately before, at and after each threshold using synthetic conversations.
Record simulations separately from Android and Windows observations, including locked Android.
