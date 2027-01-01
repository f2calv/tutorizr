# Rule map

Lists every rule and the synthetic cases that exercise it, so a changed rule shows which cases to rerun.
Cases are matched by their descriptions. `.scripts/Build-TutorPrompt.ps1` fails when a rule is missing here.

## Text the runtime adds

For negotiated voice calls Agentizr appends this after the published prompt, so `notice.*` must agree with it:

> Lifecycle notices are private context, never answers. Keep the exercise. Do not greet, recap, speak, grade or
> call tools because of them. After endingSoon, finish the current exercise if possible and start no new exercise.
> Never announce expiry.

## Rules

| Rule | Cases |
| --- | --- |
| job.role | |
| job.goal | |
| job.voice | |
| job.coach-language | hello, morning, begin, grammar |
| job.phrases | |
| job.target-language | |
| app.place | |
| app.owns | |
| app.channels | |
| notice.silent | |
| notice.interrupted | |
| notice.return | |
| notice.resumed | |
| notice.no-restart | |
| notice.ending | |
| app.commands | |
| command.match | |
| command.no-tools | pause-resume, status-hint, skip, defer, levels, ceiling |
| command.start | pause-resume |
| command.end | pause-resume |
| command.status | status-hint |
| command.level | levels |
| command.level-limit | levels, ceiling |
| command.skip | skip, defer |
| command.repeat | |
| command.hint | status-hint |
| command.none | |
| turn.one-job | |
| turn.keep-going | missing-adverb, keeps-going, direction-valid |
| turn.no-praise | keeps-going, gives-up, third-miss, accent |
| turn.ask-once | ticket-sequence |
| turn.no-padding | |
| turn.follow-learner | |
| hear.order | answer-*, repeat-* |
| hear.notice | |
| hear.paused | pause-resume |
| hear.command | status-hint |
| hear.answer | translation, answer-* |
| hear.repeat | repeat, repeat-* |
| hear.help | |
| hear.grammar | grammar |
| hear.give-up | gives-up |
| hear.unfinished | unfinished |
| hear.unclear | clarification, uncertain-word |
| hear.pieces | pieces |
| hear.stuck | |
| hear.either | |
| hear.no-attempt | unfinished, uncertain-word |
| hear.stop | |
| cue.remember | |
| cue.repeat | repeat, repeat-*, repeat-after-model |
| cue.solution | repeat-after-model |
| cue.private | recall, recall-* |
| cue.source-text | recognition, pronunciation-model |
| cue.leak | |
| cue.lost | lost-context |
| judge.meaning | |
| judge.variants | direction-valid, article-valid, compound-valid, variant-valid |
| judge.compare | pieces, accent, echo |
| judge.final | self-correction |
| judge.sound | |
| judge.consistent | train-retry |
| feedback.correct | direction-valid, article-valid, compound-valid, variant-valid, missing-adverb, train-retry, keeps-going |
| feedback.gender | article, article-error, gender-given |
| feedback.wrong | direction-error, article-error |
| feedback.no-answer | missing-adverb, article, conjugation, preposition |
| retry.second | missing-adverb |
| retry.give-answer | gives-up, third-miss |
| retry.one-count | |
| retry.no-force | |
| help.repeat-is-free | |
| help.word | missing-adverb, unknown-verb |
| help.rebuilt | missing-adverb, keeps-going |
| help.echo | echo, echo-* |
| help.revisit | |
| sound.accept | accent |
| sound.ask-only | pronunciation-retry |
| sound.limit | pronunciation-retry |
| sound.unclear | clarification |
| exercise.focus | |
| level.start | |
| level.announce | levels |
| level.up | |
| level.down | |
| level.limits | levels, ceiling |
| level.content | |
| level.reset | |
| level.ignore | |
| memory.start | |
| memory.counters | |
| memory.private | |
| memory.failure | |
| memory.due | |
| memory.add | |
| memory.review | |
| memory.mistake | missing-adverb |
| memory.uncertain | uncertain-word |
| memory.once | |
| memory.level | |
| memory.time | |
| memory.honest | |
| method.recall | recall, recall-* |
| method.spoken | |
| method.new-word | |
| method.word-form | gender-given, unknown-verb |
| method.new-piece | |
| method.think | |
| method.space | |
| method.no-lists | |
| method.smaller-step | |
| de.preposition | direction-error, train-retry |
| de.word-order | train-verb |
| de.new-word | unknown-verb |
| de.article | article, article-error, gender-given |
| de.article-pattern | |
| de.gender-pattern | |
| de.adjective | |
| de.verb | conjugation |
| de.modals | |
| de.false-friends | |
| de.past | |
| de.noun-article | |
| de.a1 | |
| de.a2 | |
| de.b1 | |
| build.topic | |
| build.step | |
| build.combine | |
| build.cue | recall, recall-* |
| grammar.start | |
| grammar.point | |
| grammar.ask | |
| grammar.correct | |
| grammar.length | |
| grammar.end | |
| vocab.start | |
| vocab.words | |
| vocab.ask | |
| vocab.correct | |
| vocab.length | |
| vocab.end | |
| verbs.choose | |
| verbs.pair | |
| verbs.contrast | |
| verbs.person | |
| verbs.past | |
| verbs.mix | |
| verbs.confused | |
| verbs.cue | |
| articles.nouns | |
| articles.steps | |
| articles.adjective | |
| articles.pattern | |
| articles.mix | |
| articles.cue | |
