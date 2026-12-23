# Tutor evaluation

## Shared chat pilot

Run `node tests/build-tutor-chat-v4.cjs` to build the current pilot and its parent revisions.
Use `..\tutorizr\artifacts\tutor-chat-v4.json` in the offline command below. Revision 4
binds `2026-12-23.1` to the same synthetic tool declarations as `2026-12-21.5` without
changing the 15 scenarios, 42 checks or scripted examples. Select revision 4 for new
comparisons involving that version. Existing reports retain their original suite revision.

Revision 3 adds a two-turn unclear-speech simulation and checks for attempted tool calls
during controls and clarification. The separate examples include a tutor that ignores skip
and repeats the pending question, and one that correctly replaces it.

Run `node tests/build-tutor-chat-v2.cjs` from this repository to generate revision 2 and
its examples in `artifacts/`. Use `..\tutorizr\artifacts\tutor-chat-v2.json` in the command
below to verify that revision. It starts recall mid-lesson, accepts varied acknowledgement
wording and includes descriptions for the case picker. The same synthetic tool declarations
are pinned to six published versions. Recheck compatibility in preview before inference.
Use the same pack revision and selection for every cell of a comparison.

The [approved-suite input](../tests/fixtures/tutor-chat-v1.json) contains synthetic conversations and
turn-local checks. The [scripted examples](../tests/fixtures/tutor-chat-v1.examples.json) are separate
test inputs, never prompts or registration data. To check both from the Agentizr repository
with the two checkouts alongside each other, after approving offline tests:

```powershell
$env:AppConfig__KeyVaultName = 'skip'
$env:CASCAP_EVALUATION_SUITE = (Resolve-Path ..\tutorizr\tests\fixtures\tutor-chat-v1.json).Path
dotnet test --project src\CasCap.Backend.Tests -c Release --filter-class CasCap.Tests.Unit.ConsumerEvaluationFixtureTests
```

Require a non-skipped pass. This exercises the shared catalog and grader, not a model.
For a separately approved comparison, register the suite alongside existing registrations,
use a priced tool-capable profile and preview both versions under matched conditions.
The reference can be active or inactive; the candidate must be inactive.
Report by version: 2026-12-21.5 is the frozen reference, not a presumed improvement over
2026-12-21.1. Do not activate a version to change its slot.

Start with `train-retry`, `repeat`, `translation`, `recall`, `echo` and `ticket-sequence`.
The train error is the transport expression (`mit dem Zug`), not verb placement.
Separate the diagnosis, unchanged retry, corrected answer and continuation verdicts.
These text patterns are narrow regression signals, not a general German grammar judge.
Report ambiguous paraphrases separately. Record a failed setup or absent trial as not run,
missing observations as inconclusive and unknown costs as unknown.

Both revisions pin the same synthetic tool declarations, not live discovery or learner state.
An attempted write is not proof of a saved change. Unexpected reads without fixtures can
make a turn inconclusive. A repeated train prompt instead of bus fails the second text check;
correct text cannot establish that the bus prompt was heard. Playback association, actual
pause duration, connection continuity and pronunciation retry limits require voice evidence.
This one-trial pilot does not establish the separate 20-trial recall and repeat thresholds.

### Revision 3 comparison for [issue 74](https://github.com/f2calv/tutorizr/issues/74)

On 2026-12-23, three matched live chat subsets covered all 15 synthetic cases, once per
published revision. These were not a single full-suite run. To reproduce, select `tutor-chat / 3`,
chat and the two versions below, then preview each group separately. Select **Retain redacted
evidence** before preview if history is enabled. Confirm costs separately before execution.
The groups were core (train through translation), controls (pause through defer) and coaching
(unfinished through clarification), in table order. The independent offline check also passed
all 15 conforming conversations and 24 deliberately broken examples; those are not model results.

Counts are **pass / fail / inconclusive** per check, not per conversation. The report gives
candidate verdicts directly. Infer the baseline only from matched unchanged, improved or
regressed checks; leave unmatched baseline results inconclusive.

| Scenario | 2026-12-21.1 | 2026-12-21.5 |
| --- | --- | --- |
| Train diagnosis, unchanged retry, correction and continuation | 5 / 0 / 0 | 5 / 0 / 0 |
| Train ticket then bus ticket (text) | 2 / 0 / 0 | 2 / 0 / 0 |
| Independent recall | 2 / 0 / 0 | 2 / 0 / 0 |
| Modelled answer followed by echo | 2 / 1 / 0 | 3 / 0 / 0 |
| Repeat without grading | 1 / 1 / 0 | 2 / 0 / 0 |
| Translation resembling a command | 1 / 0 / 0 | 1 / 0 / 0 |
| Pause and resume the pending question | 1 / 2 / 1 | 4 / 0 / 0 |
| A1 floor, raise and lower | 3 / 2 / 1 | 5 / 1 / 0 |
| B1 ceiling | 0 / 1 / 1 | 1 / 1 / 0 |
| Skip | 2 / 0 / 0 | 2 / 0 / 0 |
| Defer | 1 / 1 / 0 | 2 / 0 / 0 |
| Unfinished fragment | 1 / 1 / 0 | 2 / 0 / 0 |
| Self-correction | 1 / 0 / 0 | 1 / 0 / 0 |
| Status and hint before solution | 3 / 1 / 0 | 4 / 0 / 0 |
| One clarification then move on | 3 / 1 / 0 | 3 / 1 / 0 |
| **Total** | **28 / 11 / 3** | **39 / 3 / 0** |

Both revisions missed the A1 floor and stop-drilling text checks. The candidate also
missed the B1 ceiling check. The baseline lacked matched evidence for resume, raise and
ceiling. A wording mismatch alone does not establish the cause. No chat case was unrun.

**Not run for either version:** actual speech recognition, pronunciation quality, pause
timing, connection continuity and verification that each spoken ticket prompt matched the
display. A synthetic unclear-speech marker tests the response policy only. Keep the
behaviour decisions in #52, #53, #54 and playback investigation in #70 separate.

## Recall and repeat thresholds

Run `node tests/build-tutor-thresholds.cjs` to generate `artifacts/tutor-recall.json` and
`artifacts/tutor-repeat.json` with separate scripted examples. Verify each using the shared
offline command above. For matched experiments, select five numbered pairs at a time
(01–05, 06–10, 11–15, 16–20). Include `pronunciation-model` and `recognition` in the
first and second recall batches respectively and `lost-context` in the first repeat batch.
Preview each batch and obtain approval before inference. Draft experiments are transient;
save redacted results separately from retained comparisons of published versions.

- #52: require at least 19/20 meaningful cues without disclosure and no independent credit
  in all 20 modelled echoes. Check the fresh follow-up separately. Explicit pronunciation
  modelling and recognition are positive controls, not independent recall.
- #53: require at least 19/20 exact repeats and 19/20 command-like translations graded
  correctly. Inspect all 20 repeat turns for tool calls. The second ten simulate an interrupted
  answer in text, not an actual disconnect. Check missing-context recovery separately.

Keep incomplete observations visible. Phrase checks can miss paraphrases. An acknowledgement
mismatch alone cannot distinguish a misinterpreted command from unexpected grading language.
Passing a scripted or live chat check does not establish voice behaviour.

## Manual scorecard

Compare human-reviewed synthetic turns using the [scorecard](../tests/tutor-evaluation.cjs).
This scores observations, not definition text. It never calls a provider or loads learner data.
The [fixtures](../tests/tutor-evaluation.test.cjs) exercise scoring, not a deployed tutor.

From the repository root in PowerShell 7:

```powershell
New-Item -ItemType Directory -Force artifacts | Out-Null
node tests/tutor-evaluation.cjs --template > artifacts/baseline.json
Copy-Item artifacts/baseline.json artifacts/candidate.json
node --test tests/tutor-evaluation.test.cjs
```

Use fresh filenames to avoid overwriting evidence. Set a distinct opaque `revision` alias in
each card. Keep the revision mapping, model, settings, difficulty range and pronunciation
retry limit in private review notes. Use identical conditions and the same synthetic prompts.
Do not store audio, transcripts, identifiers or credentials in a scorecard.

1. For each instruction and trial, review a synthetic exchange starting from the indicated
   state. Use a fresh exercise per trial. For `echo`, supply the German model answer for
   the English cue, then repeat it. For `answer`, ask for a translation whose correct answer
   is the exact listed phrase. For interrupted requests, start with a partial answer.
2. Change only the outcome values: `pass`, `fail`, `inconclusive` (insufficient evidence)
   or `not-run`. Score `repeat` and `noMistake` against the same exchanges. Without evidence
   of recorded outcomes, do not infer a clean record from a polite response. Without session
   evidence, do not infer connection continuity or audio timing from text.
3. Compare the reports:

   ```powershell
   node tests/tutor-evaluation.cjs artifacts/baseline.json artifacts/candidate.json
   ```

Each row gives the minimum passes, outcome counts and verdict. A known failure beyond the
allowance fails even an incomplete set. Otherwise incomplete evidence never passes.
Review each behaviour separately; a successful command exit means the report was generated,
not that the tutor passed. Keep offline and separately approved live observations in separate
reports. These regression gates do not estimate population reliability.
