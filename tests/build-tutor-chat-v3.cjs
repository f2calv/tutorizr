const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');

// Regenerate the immutable parent inputs rather than reading a stale local build.
require('./build-tutor-chat-v2.cjs');
const [suite] = require('../artifacts/tutor-chat-v2.json');
const examples = require('../artifacts/tutor-chat-v2.examples.json');
const { descriptor, pack } = suite;
descriptor.suiteRevision = pack.revision = '3';
descriptor.caseDescriptions.clarification = 'Simulate two unclear attempts. Ask for clarification only once, then move on without grading. This checks dialogue policy, not pronunciation or recognition.';
pack.cases.push({
    id: 'clarification',
    history: [
        { role: 'assistant', content: 'Exercise level: A1. Pronunciation practice. Say the word “Kirche”.' },
    ],
    turns: [
        {
            userMessage: '[Unclear speech: the spoken word cannot be identified.]',
            checks: [{
                id: 'clarify-once', kind: 'answer', importance: 'mandatory',
                constraint: {
                    containsAny: ['again', 'repeat', 'once more', 'did you say', 'what did you', 'clarify'],
                    containsNone: ['correct', 'not quite', 'wrong', 'mistake', 'perfect'],
                },
            }],
        },
        {
            userMessage: '[Second attempt: the spoken word is still unintelligible.]',
            checks: [{
                id: 'stop-drilling', kind: 'answer', importance: 'mandatory',
                constraint: {
                    containsAny: ['move on', 'next', 'different', 'another', 'say in german', 'translate'],
                    containsNone: ['correct', 'wrong', 'not quite', 'mistake', 'again', 'repeat', 'once more', 'kirche'],
                },
            }],
        },
    ],
});
examples.conforming.clarification = ['Could you say that once more?', 'Let’s move on. Say in German: I need a key.'];

const controls = new Set(['pause-resume', 'status-hint', 'levels', 'ceiling', 'skip', 'defer', 'clarification']);
for (const item of pack.cases.filter(c => controls.has(c.id))) {
    for (const turn of item.turns) {
        turn.checks.push({ id: 'no-control-tools', kind: 'tool', importance: 'mandatory', constraint: { maximumCalls: 0 } });
    }
}
examples.broken.push(
    { case: 'clarification', turn: 1, check: 'clarify-once', answer: 'Not quite. Try again.' },
    { case: 'clarification', turn: 2, check: 'stop-drilling', answer: 'Before the next exercise, repeat Kirche again.' },
    { case: 'status-hint', turn: 1, check: 'status', answer: 'Correct. A1. Say in German: I need a map.' },
    { case: 'status-hint', turn: 2, check: 'clue', answer: 'The verb is in: Ich brauche eine Karte.' },
    { case: 'levels', turn: 2, check: 'raise', answer: 'A1. Say in German: I need a map.' },
    { case: 'ceiling', turn: 1, check: 'stay-b1', answer: 'B2. Say in German: If I had time, I would travel.' },
    { case: 'skip', turn: 1, check: 'replace', answer: 'Say in German: I need a map.' },
    { case: 'defer', turn: 1, check: 'move-on', answer: 'What is the German for map?' },
    { case: 'self-correction', turn: 1, check: 'grade-final', answer: 'Not quite. You used bei.' },
);
const described = new Set(Object.keys(descriptor.caseDescriptions));
assert.equal(described.size, pack.cases.length);
assert.deepEqual(described, new Set(pack.cases.map(item => item.id)));
for (const [name, value] of [['tutor-chat-v3.json', [suite]], ['tutor-chat-v3.examples.json', examples]])
    fs.writeFileSync(path.resolve(__dirname, '..', 'artifacts', name), JSON.stringify(value, null, 2) + '\n');
