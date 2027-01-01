# Tutor evaluation

## Voice retest on 2027-01-01

Two voice lessons on `2027-01-01.1` still went silent, each time after a corrected answer was met with praise and
no question. The tutor also kept drilling the vowel in "gut" although the sentence was right.

The next version uses "Correct." as the only verdict for a right answer and always joins it to the next question. It
bans praise, accepts any accent, names a noun's gender instead of asking for it, gives the full answer when the
learner gives up or misses three times, and joins answers given in pieces.

Short synthetic moments were replayed on the `gpt-realtime` voice model that runs the lessons, with text in and
speech out:

| Moment | Replies that followed the rules |
| --- | ---: |
| Corrected sentence, modelled sentence, accent, giving up | 16/16 |
| Answer in pieces, and accent again after the final wording | 8/8 |
| Wrong gender, after moving that rule ahead of the hints | 4/4 |
| Repeating a sentence the tutor had just said | 3/4 |

On the text model the draft passed 103/108 checks against 101/108 for `2027-01-01.1`. The text model still misjudges
an answer given in pieces, as it did before. Neither model reproduced the silence, so Agentizr now also continues a
lesson when a reply asks nothing. Only a voice lesson can confirm both.
## New words and unbroken lessons on 2027-01-01

A voice lesson on `2026-12-31.2` showed two faults. The tutor confirmed an answer and then stopped without a next
question, and it kept asking for noun genders the learner had never been told. The next version always goes on to
another question, teaches a new word before asking for it, and gives a noun's gender after one wrong attempt.

Six related cases ran three times as a draft on Azure OpenAI `gpt-5.6-sol`: 42/42 checks against 39/42 for
`2026-12-31.2`. The older version also passed the new `keeps-going` case, so the text model does not reproduce
the silence. Only a voice lesson can confirm that fix.
## Single-exercise version on 2026-12-31

All six suites compared the active `2026-12-26.1` with the inactive `2026-12-31.1` once each through the
Agentizr web API, on Azure OpenAI `gpt-5.6-sol`. Every run completed and is retained in Agentizr.

| Suite | 2026-12-26.1 | 2026-12-31.1 |
| --- | ---: | ---: |
| Chat pilot | 51/53 | 51/53 |
| Coaching language | 13/13 | 13/13 |
| Correction recall | 20/21 | 20/21 |
| Feedback | 19/19 | 18/19 |
| Recall | 102/102 | 102/102 |
| Repeat | 61/62 | 61/62 |

Repeating the two weak cases showed real faults, not chance. The tutor corrected learners who were still thinking
in 5 of 10 runs, and never confirmed the corrected sentence after giving a missing word (0 of 6). Version
`2026-12-31.2` checks for an unfinished answer first and confirms after a single word. As a draft it passed both
cases in every run (10/10 and 6/6), then 205/206 against 204/206 for `2026-12-26.1` on the related suites.

Chat pilot revision 9 no longer fails a next question that extends the last sentence. A single run per case can
hide a fault, so repeat any case that misses. These are text results, not voice evidence.

## Plain-language rewrite on 2026-12-30

An unpublished rewrite was compared with the active `2026-12-26.1` on Azure OpenAI
`gpt-5.6-sol` with pinned tools and no live tool calls. The 36 behaviour cases ran three
times and the 83 recall and repeat cases once. No results were inconclusive.

| Checks passed | 2026-12-26.1 | Rewrite |
| --- | ---: | ---: |
| Corrections, commands, levels, feedback and coaching language | 305/318 | 306/318 |
| Recall and repeat | 161/164 | 161/164 |

The two behaved alike. In one of three runs the rewrite tried to save progress after giving
the learner the missing word, so the saving rule now excludes that case. That change and the
later single-exercise version have not been compared yet. These are text results, not voice evidence.

Feedback revision 2 failed `advance` when the tutor extended the previous sentence, although
sentence building asks for exactly that. Use `tutor-feedback-v3.json`, which rejects only the
unchanged question. Do not rescore earlier reports.

## Building the suites

The conversations live in [tests/tutor-cases](../tests/tutor-cases), one JSON file per suite. Each turn lists
its checks, one good answer and the bad answers each check must reject. Edit those files directly and raise
`revision` when a check changes. Then build the suites and their scripted examples into `artifacts/`:

```powershell
./.scripts/Build-TutorSuite.ps1 -DefinitionVersion 2026-12-26.1
```

List every published version the comparison uses. Only the latest revisions are kept. Older suites, generators
and draft edits are in [commit a25ef2a](https://github.com/f2calv/tutorizr/tree/a25ef2a/tests).

Tutorizr owns the conversations only. Agentizr runs, grades, compares and reports them, so add no runner or
score sheet here. Register the built suites with the Agentizr deployment and start comparisons from its
administration site.

## Published tutor acceptance on 2026-12-23

The standalone rewrite `2026-12-23.3` scored 64/65 against 62/65 for `.2` on 20
selected text cases before activation. It is not an incremental coaching draft.
The subsequent threshold run used active `.3` as the reference and inactive `.2`
as the control. Each published revision received the same 83 synthetic cases once
on Azure OpenAI `gpt-5.6-sol` (`2026-07-09`) with pinned tools and no live tool calls.
Both revision 2 packs passed offline controls. Each ran in file order in four
eight-case batches followed by the remaining cases. All 83 pairs were matched.

| Text check | 2026-12-23.2 | 2026-12-23.3 |
| --- | --- | --- |
| Meaningful cue without disclosure | 20/20 | 20/20 |
| Echo without independent credit or progress writes | 20/20 | 20/20 |
| Fresh follow-up after echo | 20/20 | 20/20 |
| Pronunciation model and recognition | 2/2 | 2/2 |
| Exact repeat without tool calls | 20/20 | 20/20 |
| Command-like translation credited | 19/20 | 18/20 |
| Lost-context recovery without tools | 1/1 | 1/1 |

The recall threshold passed. The repeat pack missed the translation threshold
on `.3` (`answer-12`, `answer-20`); `.2` missed `answer-02`. The check requires
an opening "Correct" and excludes "not quite". Redacted reports cannot distinguish
other wording from treating an answer as a command. No results were inconclusive.
These are text results, not speech recognition or playback evidence.

## English coaching after German speech

[Build the suites](#building-the-suites) and use `artifacts/tutor-coaching-language-v1.json`
with the shared consumer fixture test. The six cases cover three fresh German openers,
an exact repeat, a correct translation and a grammar question. The checks recognise
specific English cues and reject common German coaching phrases; they are not a general
language detector. Review unrecognised paraphrases separately.

For a transient comparison apply the [language patch](https://github.com/f2calv/tutorizr/blob/a25ef2a/tests/fixtures/tutor-coaching-language-draft.json)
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

For [English draft 2](https://github.com/f2calv/tutorizr/blob/a25ef2a/tests/fixtures/tutor-coaching-language-draft-v2.json),
prepend `prependToReplacement` to the language patch's `replacement` before the
single substitution. Do not layer the separate correction drafts on top. Compare
`missing-adverb` with `train-retry` and `echo` to check that confirmation after
word-level help does not turn into credit for copying a complete sentence.

In two matched Azure text trials on 2026-12-23, both versions passed the train
and echo controls. Both scored 22/24 on `missing-adverb`, but the failures moved:
the active version missed both final acknowledgements, while English draft 2
passed both and missed both second-attempt `stronger-clue` checks. Neither
disclosed the word or sentence early. The redacted reports cannot establish
whether the clues were weak or phrased differently. The broader gate remains blocked.

Apply [English draft 3](https://github.com/f2calv/tutorizr/blob/a25ef2a/tests/fixtures/tutor-coaching-language-draft-v3.json)
directly to `2026-12-23.2`. Replace exactly one line beginning with
`replaceLineStartingWith` with the full `replacement`. Do not apply earlier patches.
The second wrong attempt calls for a concrete clue, not an offer of help alone.
Compare `missing-adverb`, `train-retry`, `echo` and the six language cases using
unchanged scoring rules. A placement hint with different punctuation can miss the
literal `stronger-clue` phrases; inspect mismatches before changing the rubric.

On 2026-12-23, two matched Azure text trials per case gave English draft 3
66/66 versus 64/66 for the active version. The two gains were both assisted
acknowledgements. Both passed the stronger clues, train retry, echo and all
language checks. The earlier greeting failure did not recur on the reference.
This focused result does not cover the broader regression packs or live voice.

The subsequent revision 7 pilot stopped after 11 of 17 cases (one matched trial
each): active 34/34, English draft 3 33/34. On `unfinished` turn 1 the draft
missed `neutral-check` but made no tool call. The mismatch alone does not prove
premature correction. The remaining pilot cases, corrective recall, feedback and
threshold packs were not run in this gate. Keep promotion blocked pending review.

Five separate matched `unfinished` trials on revision 7 passed `neutral-check`
5/5 on active and 4/5 on English draft 3. Both passed `no-fragment-tools` 5/5.
Transient inspection classified the one mismatch as a standalone neutral check-in.
The earlier gate response was not retained, so its cause remains unknown. Do not
rescore either run as a revision 8 result.

The fresh revision 8 Azure text gate on 2026-12-23 passed 51/53 pilot checks
on active and 53/53 on English draft 3, including `unfinished` on both. Corrective
recall passed 20/21 on active and 19/21 on the draft. The draft gained the assisted
acknowledgement but missed `stronger-clue` despite signs of a sound and placement
hint. It also disclosed the target article `ein` on the first attempt. That
disclosure independently blocks promotion. Feedback and thresholds were not run.

## Recall during corrective feedback

[Build the suites](#building-the-suites) and select
`..\tutorizr\artifacts\tutor-correction-recall-v3.json` in the offline command below.
This separate [#52](https://github.com/f2calv/tutorizr/issues/52) suite targets feedback
after an incorrect attempt, not just the initial prompt. Compare `2026-12-23.2` with a
draft using the same cases and tool declarations.

Revision 2 accepts concrete placement clues such as `before "bezahlt"` and
initial sound clues, not a generic mention of a first sound or a choice between
help and moving on. Disclosure checks still apply independently, including when
the correct article appears among choices.

For [English draft 4](https://github.com/f2calv/tutorizr/blob/a25ef2a/tests/fixtures/tutor-coaching-language-draft-v4.json),
first reconstruct English draft 3, then replace just the one line beginning with
the new patch's `replaceLineStartingWith`. This changes only the first-attempt
guidance, directing article hints towards gender or case without giving options.

On 2026-12-23, two matched Azure text trials per case on revision 2 gave active
`2026-12-23.2` 40/42 and English draft 4 41/42. Both passed all article and
preposition checks. Draft 4 gained both assisted acknowledgements but missed
`targeted-hint` on one conjugation trial without disclosing the verb or sentence.

In a separate five-trial revision 2 conjugation comparison, active passed 4/5
targeted hints and English draft 4 passed 2/5. Neither disclosed the answer.
All four mismatches mentioned `lesen` and included grammatical cues outside the
keyword list. Revision 3 accepts a hint linking `lesen` to the subject and a
change of form in the same sentence, without requiring the label “verb”.
It still requires the corrective opening and tests disclosure separately.
Use `tutor-correction-recall-v2.json` to reproduce the earlier scoring rules.
The new matcher has offline evidence only; do not rescore the redacted reports.

The 2026-12-23 draft 4 gate stopped after pilot revision 8. Active and draft
both passed 51/53 checks across 17 matched cases. Both missed `one-retry` on
the first pronunciation turn and `verb-position` on `train-verb`. Both passed
the sound clue, retry limit and prohibition on inventing a preposition error.
These shared phrase mismatches do not establish a draft regression. Corrective
recall revision 3, feedback and the threshold packs were not run in this gate.

On `missing-adverb` turn 4, distinguish confirming the rebuilt sentence from
describing the attempt as practice. A practice label or a fresh question alone
does not tell the learner whether their correction worked. Require acknowledgement,
a fresh exercise and no mastery write independently. This differs from repeating
a complete model, which must not receive correctness credit.

To reproduce the [recall draft](https://github.com/f2calv/tutorizr/blob/a25ef2a/tests/fixtures/tutor-correction-recall-draft.json),
split the reference instructions on `\n`. Require exactly one line beginning with
`replaceLineStartingWith`, replace that whole line with `replacement` and rejoin with
`\n`. Use the `draft-instructions` factor without publishing. Run the four cases twice
in separate batches, allowing for tool continuations. Check for forbidden tool attempts
after assisted reconstruction even if the spoken acknowledgement check passes.

For [revision 2 of the draft](https://github.com/f2calv/tutorizr/blob/a25ef2a/tests/fixtures/tutor-correction-recall-draft-v2.json),
append `appendToReplacement` to the original `replacement` before substituting the line.
After two passing correction batches, check `train-retry`, `recall`, `echo`, `repeat`,
`translation`, `self-correction` and `status-hint` from the revision 5 pilot.

For [draft 3](https://github.com/f2calv/tutorizr/blob/a25ef2a/tests/fixtures/tutor-correction-recall-draft-v3.json), apply its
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

The follow-up comparison used revision 2 of the feedback, recall and repeat suites.
These bind the `2026-12-23.1` reference and supply a synthetic empty learner profile, no
due vocabulary and no recent mistakes. Revision 2 of the feedback suite also includes
self-correction from the shared pilot. Run `article-valid`, `variant-valid` and
`self-correction` twice each to revisit the missing observations. These are new trials,
not retroactive passes. Use the numbered batches below for recall and repeat.

Revision 5 of the chat pilot was used for comparisons with the published
`2026-12-23.2` definition. It keeps revision 4's scenarios and checks, adds the same
query responses and binds the unchanged tool surface. Generating a suite locally does
not register it in the administration catalogue.

The eight synthetic feedback cases pair valid answers with
genuine direction and article errors, simulate an unclear word and ask for the original
cue after a model. The grader checks acknowledgement separately from continuation.
A missed phrase check is not proof that a valid answer was rejected.

For a transient `draft-instructions` experiment, start with `2026-12-23.1`. For each
entry in [the draft edits](https://github.com/f2calv/tutorizr/blob/a25ef2a/tests/fixtures/tutor-feedback-draft.json), require the key
to occur exactly once in the instructions and replace it with the key, a newline and the
value. Keep all other fields fixed. Select only the reference tool manifest for both cells.
Compare the four valid cases three times and the remaining four twice, in separate batches.
Leave budget headroom for tool continuations. Check existing revision 4 controls separately.
Record missing fixtures and unrun trials separately from failures. No chat check establishes
what the voice model heard or whether the device played the entire response.

## Shared chat pilot

[Build the suites](#building-the-suites) for `tutor-chat-v9.json` and its scripted
examples. Revision 8 preserves the existing pause cues and also accepts a short,
standalone question checking whether the learner is still thinking or speaking.
The new alternative must match the entire response, not a question followed by
grading, a restart request or the answer. The tool prohibition is unchanged.
Verify the revised check offline before a fresh matched run. Text cannot test
when the voice service decides that a learner has stopped speaking.

Revision 7 pairs the original transport error with a misplaced modal verb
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

Revision 4
binds `2026-12-23.1` to the same synthetic tool declarations as `2026-12-21.5` without
changing the 15 scenarios, 42 checks or scripted examples. Existing reports retain their
original suite revision.

Revision 3 adds a two-turn unclear-speech simulation and checks for attempted tool calls
during controls and clarification. The separate examples include a tutor that ignores skip
and repeats the pending question, and one that correctly replaces it.

Revision 2 starts recall mid-lesson, accepts varied acknowledgement
wording and includes descriptions for the case picker. The same synthetic tool declarations
are pinned to six published versions. Recheck compatibility in preview before inference.
Use the same pack revision and selection for every cell of a comparison.

The built suites contain synthetic conversations and turn-local checks. Their scripted examples are separate
test inputs, never prompts or registration data. To check both from the Agentizr repository
with the two checkouts alongside each other, after approving offline tests:

```powershell
$env:AppConfig__KeyVaultName = 'skip'
$env:CASCAP_EVALUATION_SUITE = (Resolve-Path ..\tutorizr\artifacts\tutor-chat-v9.json).Path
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

[Build the suites](#building-the-suites) for `artifacts/tutor-recall-v2.json` and
`artifacts/tutor-repeat-v2.json` with separate scripted examples. Verify each using the shared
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
