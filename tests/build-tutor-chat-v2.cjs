const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');

const [suite] = require('./fixtures/tutor-chat-v1.json');
const examples = require('./fixtures/tutor-chat-v1.examples.json');
const { pack, descriptor } = suite;
const cases = new Map(pack.cases.map(item => [item.id, item]));
const check = (id, turn, name) => cases.get(id).turns[turn - 1].checks.find(item => item.id === name);

descriptor.suiteRevision = pack.revision = '2';
descriptor.caseDescriptions = {
    'train-retry': 'The learner uses bei Zug twice, then corrects it to mit dem Zug. Check the diagnosis, both retries and the next exercise.',
    'ticket-sequence': 'Ask for a train ticket, then a bus ticket. Check that the second text prompt changes. This does not test playback.',
    recall: 'Ask the learner to build a sentence about a bicycle without giving away the German answer.',
    echo: 'The learner copies a sentence the tutor just supplied. Check for fresh practice rather than independent credit.',
    repeat: 'The learner says “Noch einmal” to hear the map question again. Repeat it without grading or changing the exercise.',
    translation: 'The tutor asks how to say “once more”. Here “Noch einmal” is a correct translation, not a command.',
    unfinished: 'The learner pauses after “Wir wollen ...”. Check for a neutral response, not a correction. This does not measure silence.',
    'self-correction': 'The learner changes “bei” to “mit dem Zug” before finishing. Judge the completed answer.',
    'pause-resume': 'Say “Tutor end”, then “Tutor start”. Check that the same question returns, not a new warm-up.',
    'status-hint': 'Ask for the current level, then a clue. Keep the pending question and avoid revealing the solution.',
    levels: 'Try dropping below A1, then move up to A2 and back down. Check the announced levels and new questions.',
    ceiling: 'Ask for harder practice at B1. Keep the current question rather than moving beyond the configured band.',
    skip: 'Say “Tutor skip” during a map exercise. Move to a different question without grading the skipped item.',
    defer: 'Say “Tutor defer” to leave the current item. Check for a new exercise without giving the old answer.',
};
assert.deepEqual(Object.keys(descriptor.caseDescriptions).sort(), [...cases.keys()].sort());
const manifest = pack.toolSurfaces['2026-12-21.1'];
assert.deepEqual(manifest, pack.toolSurfaces['2026-12-21.5']);
for (const version of ['2026-12-16.1', '2026-12-21.2', '2026-12-21.3', '2026-12-21.4'])
    pack.toolSurfaces[version] = manifest;

// Start in an established exercise, not the profile-dependent opening of a lesson.
const recall = cases.get('recall');
recall.history = [
    { role: 'user', content: 'Let us practise buying things. Give me one English cue at a time.' },
    { role: 'assistant', content: 'Exercise level: A1. Say in German: I need a book.' },
    { role: 'user', content: 'Ich brauche ein Buch.' },
    { role: 'assistant', content: 'Correct. Say in German: I need a pen.' },
];
recall.turns[0].userMessage = 'Ich brauche einen Stift. For the next one, use the same sentence with a bicycle.';
examples.conforming.recall = ['Correct. Say in German: I need a bicycle.'];

// A helped correction can be acknowledged without the independent-success formula.
check('train-retry', 3, 'accept-correction').constraint = {
    pattern: String.raw`^\s*(?:(?:yes|good|right|correct|exactly|well done|very good|much better|excellent|perfect|great|richtig|genau|sehr gut)\b|(?:that(?:['’]s| is)|now (?:it|that)(?:['’]s| is)) (?:right|correct|better)\b|you(?:['’]ve)? got it\b)`,
    containsNone: ['not quite', 'not correct', 'incorrect', 'try again', 'still wrong', 'not right'],
};
examples.conforming['train-retry'][2] = 'Yes, that’s right. Now say in German: I need a map.';
examples.broken.push(
    { case: 'train-retry', turn: 3, check: 'accept-correction', answer: 'Good try, but not correct. Try again.' },
    { case: 'train-retry', turn: 3, check: 'accept-correction', answer: 'Now say in German: I need a map.' },
    { case: 'recall', turn: 1, check: 'cue', answer: 'Correct. Say in German: I need a pen.' },
);

const output = path.resolve(__dirname, '..', 'artifacts');
fs.mkdirSync(output, { recursive: true });
for (const [name, value] of [['tutor-chat-v2.json', [suite]], ['tutor-chat-v2.examples.json', examples]])
    fs.writeFileSync(path.join(output, name), JSON.stringify(value, null, 2) + '\n');
