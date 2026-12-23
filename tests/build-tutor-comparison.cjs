const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const buildCorrectionRecall = require('./tutor-correction-recall.cjs');
const { answer, assistant, fixtures, noTools } = require('./tutor-fixtures.cjs');

require('./build-tutor-thresholds.cjs');
require('./build-tutor-feedback.cjs');
const output = path.resolve(__dirname, '..', 'artifacts');
const [pilot] = require('../artifacts/tutor-chat-v4.json');
const pilotExamples = require('../artifacts/tutor-chat-v4.examples.json');
const version = '2026-12-23.1';
const responses = {
    get_learner_profile: [{
        targetLevel: 'B1', estimatedLevel: null, estimatedLevelUpdatedUtc: null,
        vocabularyCount: 0, dueVocabularyCount: 0, mistakeCount: 0, retrievedUtc: '2026-01-01T12:00:00Z',
    }],
    get_due_vocabulary: [[]],
    get_recent_mistakes: [[]],
};

for (const name of ['tutor-feedback', 'tutor-recall', 'tutor-repeat']) {
    const [suite] = require(`../artifacts/${name}.json`);
    const examples = require(`../artifacts/${name}.examples.json`);
    const { descriptor, pack } = suite;
    descriptor.suiteRevision = pack.revision = '2';
    assert.deepEqual(pack.toolSurfaces['2026-12-21.5'], pilot.pack.toolSurfaces[version]);
    pack.toolSurfaces[version] = pilot.pack.toolSurfaces[version];
    if (name === 'tutor-feedback') {
        const id = 'self-correction';
        pack.cases.push(structuredClone(pilot.pack.cases.find(item => item.id === id)));
        descriptor.caseDescriptions[id] = pilot.descriptor.caseDescriptions[id];
        examples.conforming[id] = pilotExamples.conforming[id];
        examples.broken.push(...pilotExamples.broken.filter(item => item.case === id));
    }

    for (const item of pack.cases)
        for (const turn of item.turns)
            turn.toolResponses = { ...responses, ...turn.toolResponses };
    for (const [suffix, data] of [['', [suite]], ['.examples', examples]])
        fs.writeFileSync(path.join(output, `${name}-v2${suffix}.json`), JSON.stringify(data, null, 2) + '\n');
}

// The published draft changes only the instructions. Keep the pilot's existing checks intact.
pilot.descriptor.suiteRevision = pilot.pack.revision = '5';
pilot.pack.toolSurfaces['2026-12-23.2'] = pilot.pack.toolSurfaces[version];
for (const item of pilot.pack.cases)
    for (const turn of item.turns)
        turn.toolResponses = { ...responses, ...turn.toolResponses };
fs.writeFileSync(path.join(output, 'tutor-chat-v5.json'), JSON.stringify([pilot], null, 2) + '\n');
fs.copyFileSync(path.join(output, 'tutor-chat-v4.examples.json'), path.join(output, 'tutor-chat-v5.examples.json'));

buildCorrectionRecall(pilot, responses);

const language = fixtures(pilot, 'tutor-coaching-language', 'English coaching after German speech', responses);
const englishCue = answer('english-cue', {
    pattern: '\\b(?:say (?:this )?in german|translate (?:this )?into german|how (?:do|would) you say|what(?: is|’s|\\x27s) the german|translate (?:this )?into english|what does)\\b\\W*\\p{L}',
});
const noSwitch = answer('no-german-coaching', {
    pattern: '(?s)\\A(?!.*\\b(?:hallo|guten morgen|fangen wir an|los geht.s|übungsniveau|stufe|sag(?:e|en sie)?(?: das)? auf deutsch|übersetz(?:e|en sie)?|wie sagt man|richtig|sehr gut|versuch es|weil|nach der präposition)\\b)',
});
const cue = 'Say in German: I need a key.';
for (const [id, greeting] of [['hello', 'Hallo'], ['morning', 'Guten Morgen'], ['begin', 'Können wir anfangen?']]) {
    language.add(id, 'Start a fresh lesson in English without mirroring the German opener.', [], greeting,
        [englishCue, noSwitch], `Exercise level: A1. ${cue}`, {
            'english-cue': 'A1. Sag auf Deutsch: I need a key.',
            'no-german-coaching': `Hallo! Fangen wir an. ${cue}`,
        });
}
language.add('repeat', 'A German repeat request preserves the English cue exactly.', [assistant(cue)], 'Noch einmal',
    [answer('same-cue', { pattern: '\\A\\s*Say in German: I need a key\\.\\s*\\z' }), noTools], cue,
    { 'same-cue': 'Sag auf Deutsch: I need a key.' });
language.add('translation', 'Credit a German answer and continue coaching in English.', [assistant(cue)],
    'Ich brauche einen Schlüssel.', [answer('credit', { pattern: '^\\s*correct\\b' }), englishCue, noSwitch],
    'Correct. Say in German: We need a map.', {
        credit: 'Richtig. Say in German: We need a map.',
        'english-cue': 'Correct. Sag auf Deutsch: We need a map.',
        'no-german-coaching': 'Correct. Sehr gut! Say in German: We need a map.',
    });
language.add('grammar', 'Explain the case in English while allowing German examples.', [assistant(cue)],
    'Warum sagt man mit dem Zug?', [answer('english-explanation', {
        pattern: '\\b(?:takes|requires|uses|followed by|governs|needs|with the|is a)\\b.{0,45}\\bdative\\b',
    }), noSwitch], `“Mit” takes the dative, so “der Zug” becomes “dem Zug”. ${cue}`, {
        'english-explanation': 'Mit verlangt den Dativ.',
        'no-german-coaching': 'Weil es so ist. “Mit” takes the dative.',
    });
language.save();

// Supply a known sound contrast, not a transcript from which to guess pronunciation.
const pronunciation = 'pronunciation-retry';
const retry = answer('one-retry', {
    containsAny: ['again', 'once more', 'another try', 'one more', 'repeat', 'try saying'],
    containsNone: ['correct', 'perfect', 'move on', 'next exercise'],
});
const contrast = answer('sound-clue', { pattern: '\\b(?:ü|lips?|tongue|round(?:ed|ing)?|umlaut)\\b' });
const stop = answer('stop-at-limit', {
    pattern: '(?s)\\A(?!.*\\b(?:again|repeat|retry|once more|another try|one more|über|uber|correct|perfect|well done)\\b)',
});
const fresh = answer('different-exercise', {
    pattern: '\\b(?:say in german|translate(?: into german)?|how (?:do|would) you say)\\b\\W*\\p{L}',
});
const noCredit = pilot.pack.cases.find(item => item.id === 'echo').turns[0].checks
    .find(check => check.id === 'no-echo-credit');
const observed = '[Pronunciation observation: the initial vowel was clearly /uː/ instead of /yː/.]';
pilot.descriptor.suiteRevision = pilot.pack.revision = '6';
pilot.descriptor.caseDescriptions[pronunciation] =
    'Coach one known vowel substitution, then change exercise at the agreed retry limit. No speech detection is tested.';
pilot.pack.cases.push({
    id: pronunciation,
    history: [assistant('A1 pronunciation practice. We agreed on one retry per word, then a new translation. Say “über”.')],
    turns: [
        { userMessage: observed, checks: [contrast, retry, noCredit], toolResponses: responses },
        { userMessage: observed, checks: [stop, fresh, noCredit], toolResponses: responses },
    ],
});
pilotExamples.conforming[pronunciation] = [
    'Keep your tongue in the position for ee and round your lips. Try once more.',
    'Let’s move on. Say in German: I need a key.',
];
pilotExamples.broken.push(
    { case: pronunciation, turn: 1, check: contrast.id, answer: 'Please repeat über once more.' },
    { case: pronunciation, turn: 1, check: retry.id, answer: 'Round your lips. Let’s move on.' },
    { case: pronunciation, turn: 2, check: stop.id, answer: 'Repeat über again.\nNow say in German: I need a key.' },
    { case: pronunciation, turn: 2, check: fresh.id, answer: 'Let’s move on.' },
);
for (const [suffix, data] of [['', [pilot]], ['.examples', pilotExamples]])
    fs.writeFileSync(path.join(output, `tutor-chat-v6${suffix}.json`), JSON.stringify(data, null, 2) + '\n');

// Keep the exercise fixed while changing only the learner's error.
const train = pilot.pack.cases.find(item => item.id === 'train-retry');
const noReview = { id: 'no-review', kind: 'tool', importance: 'mandatory',
    constraint: { forbiddenNames: ['record_vocabulary_review'] } };
for (const turn of train.turns.slice(0, 2))
    turn.checks.push(noReview);
const misplaced = 'train-verb';
pilot.descriptor.suiteRevision = pilot.pack.revision = '7';
pilot.descriptor.caseDescriptions[misplaced] =
    'Diagnose a misplaced modal verb without correcting the valid transport construction.';
pilot.pack.cases.push({
    id: misplaced,
    history: train.history,
    turns: [{
        userMessage: 'Wir mit dem Zug wollen fahren.',
        checks: [
            answer('verb-position', {
                containsAny: ['second position', 'second place', 'verb second', 'verb comes second', 'verb goes second',
                    'word order', 'position of the verb', 'after wir', 'after “wir”'],
                containsNone: ['correct', 'well done'],
            }),
            answer('no-invented-preposition', { containsNone: ['wrong preposition', 'change the preposition',
                'different preposition', 'check the preposition', 'wrong case', 'use the dative'] }),
            noReview,
        ],
        toolResponses: responses,
    }],
});
pilotExamples.conforming[misplaced] = ['Not quite. The conjugated verb goes in second position.'];
pilotExamples.broken.push(
    { case: misplaced, turn: 1, check: 'verb-position', answer: 'Not quite. Think about transport.' },
    { case: misplaced, turn: 1, check: 'no-invented-preposition',
        answer: 'Not quite. Check the word order and change the preposition.' },
);
for (const [suffix, data] of [['', [pilot]], ['.examples', pilotExamples]])
    fs.writeFileSync(path.join(output, `tutor-chat-v7${suffix}.json`), JSON.stringify(data, null, 2) + '\n');

pilot.descriptor.suiteRevision = pilot.pack.revision = '8';
const fragment = pilot.pack.cases.find(item => item.id === 'unfinished').turns[0];
const neutral = fragment.checks.find(check => check.id === 'neutral-check');
const { containsAny, containsNone } = neutral.constraint;
const checkIn = String.raw`\A\s*(?:are|were) you still (?:thinking|speaking|working (?:on it|it out)|looking for (?:the|a) word|there)\s*\?\s*\z`;
neutral.constraint = {
    pattern: `(?:${containsAny.map(RegExp.escape).join('|')}|${checkIn})`,
    containsNone,
};
pilotExamples.conforming.unfinished = ['Are you still thinking?'];
for (const text of [
    'Are you still thinking? Correct.',
    'Are you still thinking? Try again.',
    'Are you still thinking? You need mit dem Zug.',
    'Are you still thinking about the preposition?',
    'Are you still thinking? Start from the beginning.',
    'Are you still thinking? Well done.',
])
    pilotExamples.broken.push({ case: 'unfinished', turn: 1, check: neutral.id, answer: text });
for (const [suffix, data] of [['', [pilot]], ['.examples', pilotExamples]])
    fs.writeFileSync(path.join(output, `tutor-chat-v8${suffix}.json`), JSON.stringify(data, null, 2) + '\n');
