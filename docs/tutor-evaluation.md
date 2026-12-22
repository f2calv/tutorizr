# Offline tutor evaluation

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
