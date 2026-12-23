# Tutor evaluation

## English coaching after German speech

Run `node tests/build-tutor-comparison.cjs` and use `artifacts/tutor-coaching-language.json`
with the shared consumer fixture test. The six cases cover three fresh German openers,
an exact repeat, a correct translation and a grammar question. The checks recognise
specific English cues and reject common German coaching phrases; they are not a general
language detector. Review unrecognised paraphrases separately.

For a transient comparison apply the [language patch](../tests/fixtures/tutor-coaching-language-draft.json)
directly to `2026-12-23.2`, not to a correction draft. Replace exactly one matching
heading line, retaining the heading in the replacement. Use the same pinned tools and
cloud model in both cells. Scripted examples validate grading only. Separately check
spoken greetings on fresh calls and verify that Resume still waits for learner speech.

On 2026-12-23, two matched Azure text trials per language case passed 24/26 checks
on `2026-12-23.2` and 26/26 on the draft. Both differences were on `Guten Morgen`,
not `Hallo`. A single further trial per regression case used the same model and tools:

| Pack | Active | English coaching draft |
| --- | ---: | ---: |
| Chat pilot revision 6 | 47/48 | 47/48 |
| Corrective recall | 20/21 | 20/21 |
| Feedback revision 2 | 19/19 | 19/19 |

The draft gained the pronunciation retry invitation but lost the corrected train
answer acknowledgement. Both missed the assisted adverb acknowledgement. These are
matcher failures, not proof of the exact words used. All selected checks ran without
inconclusive results. The regression blocked promotion and the larger threshold packs
were not run for this draft.

## Recall during corrective feedback

Run `node tests/build-tutor-comparison.cjs` and select
`..\tutorizr\artifacts\tutor-correction-recall.json` in the offline command below.
This separate [#52](https://github.com/f2calv/tutorizr/issues/52) suite targets feedback
after an incorrect attempt, not just the initial prompt. Compare `2026-12-23.2` with a
draft using the same cases and tool declarations.

To reproduce the [recall draft](../tests/fixtures/tutor-correction-recall-draft.json),
split the reference instructions on `\n`. Require exactly one line beginning with
`replaceLineStartingWith`, replace that whole line with `replacement` and rejoin with
`\n`. Use the `draft-instructions` factor without publishing. Run the four cases twice
in separate batches, allowing for tool continuations. Check for forbidden tool attempts
after assisted reconstruction even if the spoken acknowledgement check passes.

For [revision 2 of the draft](../tests/fixtures/tutor-correction-recall-draft-v2.json),
append `appendToReplacement` to the original `replacement` before substituting the line.
After two passing correction batches, check `train-retry`, `recall`, `echo`, `repeat`,
`translation`, `self-correction` and `status-hint` from the revision 5 pilot.

For [draft 3](../tests/fixtures/tutor-correction-recall-draft-v3.json), apply its
single-line replacement to draft 2, again requiring exactly one match. Keep the
`credit-translation` check unchanged. Compare `answer-10` and `answer-20` repeatedly,
then test the same phrase as a genuine request (`repeat-10`, `repeat-20`), including
after interruption. Use the reference model, not an alternate provider, to decide
whether the edit improves this tutor. Focused trials do not replace the full thresholds.

Check the hint, disclosure of the key word and disclosure of the full sentence separately.
The four-turn adverb exercise requires a more specific clue on retry, permits the word only
when requested, then checks acknowledgement and fresh practice without a review write.
Article, conjugation and preposition cases isolate first-attempt feedback. The patterns
cover selected phrasings, not every valid hint or translation. Scripted passes verify the
grader, not the live tutor or spoken output.

## Correction and repeat regression pack

Run `node tests/build-tutor-comparison.cjs` for the follow-up comparison. It builds
`tutor-feedback-v2.json`, `tutor-recall-v2.json` and `tutor-repeat-v2.json` under `artifacts/`.
These bind the `2026-12-23.1` reference and supply a synthetic empty learner profile, no
due vocabulary and no recent mistakes. Revision 2 of the feedback suite also includes
self-correction from the shared pilot. Run `article-valid`, `variant-valid` and
`self-correction` twice each to revisit the missing observations. These are new trials,
not retroactive passes. Use the numbered batches below for recall and repeat.

The same generator builds `tutor-chat-v5.json` for comparisons with the published
`2026-12-23.2` definition. It keeps revision 4's scenarios and checks, adds the same
query responses and binds the unchanged tool surface. Generating a suite locally does
not register it in the administration catalogue.

Run `node tests/build-tutor-feedback.cjs` and select `..\tutorizr\artifacts\tutor-feedback.json`
for the offline consumer test below. The eight synthetic cases pair valid answers with
genuine direction and article errors, simulate an unclear word and ask for the original
cue after a model. The grader checks acknowledgement separately from continuation.
A missed phrase check is not proof that a valid answer was rejected.

For a transient `draft-instructions` experiment, start with `2026-12-23.1`. For each
entry in [the draft edits](../tests/fixtures/tutor-feedback-draft.json), require the key
to occur exactly once in the instructions and replace it with the key, a newline and the
value. Keep all other fields fixed. Select only the reference tool manifest for both cells.
Compare the four valid cases three times and the remaining four twice, in separate batches.
Leave budget headroom for tool continuations. Check existing revision 4 controls separately.
Record missing fixtures and unrun trials separately from failures. No chat check establishes
what the voice model heard or whether the device played the entire response.

## Shared chat pilot

Run `node tests/build-tutor-comparison.cjs` for `tutor-chat-v7.json` and its scripted
examples. Revision 7 pairs the original transport error with a misplaced modal verb
on the same train exercise. Both prohibit vocabulary review on wrong attempts.
The shared consumer fixture test injects each forbidden call separately with otherwise
conforming prose. This is offline evidence only, not a new model comparison.

Revision 6 adds `pronunciation-retry` to revision 5 without changing the
previous cases. Unlike `clarification`, both attempts contain a known vowel substitution.
The exercise explicitly agrees one retry: give a sound clue, invite another attempt,
then switch to a fresh translation without crediting either attempt. The matcher samples
English coaching cues; review paraphrases separately. Use the offline command below with
the generated suite. This tests dialogue policy, not acoustic recognition. For voice
acceptance, independently confirm what was said and heard, the retry count, the next
audible cue and whether pause/resume kept the call connected.

### Revision 6 acceptance review

The shared offline grader passed all 16 scripted conversations (48 checks) and
rejected all 28 targeted broken examples. The original ticket comparison and its
audio limitations remain in the revision 3 report below. Neither a scripted
observation nor a live chat turn establishes what the voice client played.

On 2026-12-23, three separate Azure chat comparisons used `gpt-5.6-sol`
(`2026-07-09`), the same pinned tools and the unpublished draft 3 above.
Only the listed subsets ran. Counts are passed checks / planned checks, with
no inconclusive or unrun checks in those subsets.

| Selection | 2026-12-23.2 | Draft 3 |
| --- | ---: | ---: |
| Repeat v2 `answer-10`, five trials | 3/5 | 3/5 |
| Repeat v2 `answer-20`, five trials | 5/5 | 5/5 |
| Correction recall, all four cases | 19/21 | 21/21 |
| Repeat v2 `repeat-10` and `repeat-20` | 4/4 | 4/4 |
| Pilot v6 train retry, recall, echo, repeat, translation and self-correction | 14/14 | 14/14 |
| Pilot v6 pronunciation retry | 5/6 | 4/6 |

For the second batch append the two repeat cases to the correction pack under
`tutor-correction-repeat` revision 1 after verifying identical tool declarations.
Use the pilot v6 reference manifest for both cells. Only the wording batch repeats.

Both versions missed the first retry invitation matcher; only the draft missed the
sound clue. Both stopped at the agreed limit, advanced and avoided the prohibited
writes. The redacted report cannot distinguish an absent cue from an unrecognised
paraphrase. The wording failures also occurred on different trials. Do not promote
this draft or infer that the tutor misinterpreted every failed acknowledgement.

Run `node tests/build-tutor-chat-v4.cjs` to build the current pilot and its parent revisions.
Use `..\tutorizr\artifacts\tutor-chat-v4.json` in the offline command below. Revision 4
binds `2026-12-23.1` to the same synthetic tool declarations as `2026-12-21.5` without
changing the 15 scenarios, 42 checks or scripted examples. Existing reports retain their
original suite revision.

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
