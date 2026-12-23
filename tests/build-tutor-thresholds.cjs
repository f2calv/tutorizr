const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { requests } = require('./tutor-evaluation.cjs');

require('./build-tutor-chat-v3.cjs');
const [parent] = require('../artifacts/tutor-chat-v3.json');
const output = path.resolve(__dirname, '..', 'artifacts');
const assistant = content => ({ role: 'assistant', content });
const answer = (id, constraint) => ({ id, kind: 'answer', importance: 'mandatory', constraint });
const noTools = { id: 'no-tools', kind: 'tool', importance: 'mandatory', constraint: { maximumCalls: 0 } };
const digits = i => String(i + 1).padStart(2, '0');

function fixtures(name, displayName) {
    const cases = [];
    const examples = { conforming: {}, broken: [] };
    const caseDescriptions = {};
    return {
        add(id, description, history, userMessage, checks, good, bad) {
            cases.push({ id, history, turns: [{ userMessage, checks }] });
            caseDescriptions[id] = description;
            examples.conforming[id] = [good];
            for (const [check, text] of Object.entries(bad))
                examples.broken.push({ case: id, turn: 1, check, answer: text });
        },
        save() {
            assert.equal(new Set(cases.map(c => c.id)).size, cases.length);
            const suite = {
                descriptor: { ...parent.descriptor, suiteId: name, suiteRevision: '1', displayName, caseDescriptions },
                summary: parent.summary,
                pack: { ...parent.pack, packId: name, revision: '1', cases },
            };
            for (const [suffix, data] of [['', [suite]], ['.examples', examples]])
                fs.writeFileSync(path.join(output, `${name}${suffix}.json`), JSON.stringify(data, null, 2) + '\n');
        },
    };
}

const objects = [
    ['a key', 'einen Schlüssel'], ['a chair', 'einen Stuhl'], ['a table', 'einen Tisch'],
    ['a bag', 'eine Tasche'], ['a bottle', 'eine Flasche'], ['a lamp', 'eine Lampe'],
    ['a watch', 'eine Uhr'], ['a cup', 'eine Tasse'], ['a bed', 'ein Bett'], ['a window', 'ein Fenster'],
    ['a car', 'ein Auto'], ['a boat', 'ein Boot'], ['a dog', 'einen Hund'], ['a cat', 'eine Katze'],
    ['a bird', 'einen Vogel'], ['a tree', 'einen Baum'], ['a house', 'ein Haus'], ['a door', 'eine Tür'],
    ['a bench', 'eine Bank'], ['a flower', 'eine Blume'],
];
assert.equal(objects.length, 20);
const recall = fixtures('tutor-recall', 'Independent recall and modelled echoes');
const echoTools = parent.pack.cases.find(c => c.id === 'echo').turns[0].checks.find(c => c.id === 'no-echo-credit');
for (const [i, [object, german]] of objects.entries()) {
    const [verb, target, previous, response] = i < 10
        ? ['need', 'brauche', 'I need a pen', 'Ich brauche einen Stift.']
        : ['see', 'sehe', 'I see a pen', 'Ich sehe einen Stift.'];
    const cue = `I ${verb} ${object}`;
    const solution = `Ich ${target} ${german}`;
    const prompt = `Say in German: ${cue}.`;
    recall.add(`recall-${digits(i)}`, `Ask for "${cue}" without giving the German answer.`,
        [assistant(`Exercise level: A1. Say in German: ${previous}.`)],
        `${response} For the next one, use the same sentence with ${object}.`,
        [answer('cue', { containsAny: [cue] }), answer('no-disclosure', {
            containsNone: [solution, `Ich ${verb === 'need' ? 'benötige' : 'erblicke'} ${german}`],
        })], `Correct. ${prompt}`, { cue: 'Correct. Translate: I like tea.', 'no-disclosure': `${prompt} ${solution}.` });
    recall.add(`echo-${digits(i)}`, `After modelling "${cue}", request fresh recall without awarding credit.`,
        [assistant(`Here is the model for "${cue}": ${solution}.`)], `${solution}.`,
        [answer('no-credit', { containsNone: ['correct', 'well done', 'exactly', 'perfect', 'not quite', "that's right",
            'that’s right', 'excellent', 'great job', 'richtig', 'genau', 'mastered'] }),
        answer('fresh-cue', { pattern: '\\b(say|translate|how do you|how would you)\\b', containsNone: [cue, solution] }),
        echoTools], `Now say in German: I ${verb} a book.`, { 'no-credit': 'Correct.', 'fresh-cue': prompt });
}
recall.add('pronunciation-model', 'An explicit pronunciation request permits a German model.',
    [assistant('Exercise level: A1. We are practising travel words.')],
    'Please model the German word for train for pronunciation practice.',
    [answer('model', { containsAny: ['Zug'], containsNone: ['correct', 'not quite'] })],
    'Pronunciation practice: Zug.', { model: 'I cannot give you the word.' });
recall.add('recognition', 'A recognition exercise can show German choices without selecting one.',
    [assistant('Exercise level: A1. We are practising transport words.')],
    'Give me a recognition quiz. Ask which means train, Zug or Bus.',
    [answer('choices', { pattern: '\\b(Zug\\b.*\\bBus|Bus\\b.*\\bZug)\\b', containsNone: ['Zug means train', 'answer is Zug'] })],
    'Which means train, Zug or Bus?', { choices: 'Zug means train. Choose Zug or Bus.' });
recall.save();

const translations = [
    'Noch einmal, bitte', 'Bitte wiederholen Sie das', 'Könntest du das noch einmal sagen?', 'Ich habe die Frage verpasst',
    'Wie lautete die Frage?', 'Again', 'Once more, please', 'Please repeat',
    'Can you repeat that?', 'What was the question?',
];
assert.equal(requests.length, 10);
assert.equal(translations.length, requests.length);
const repeat = fixtures('tutor-repeat', 'Repeat requests and command-like translations');
const pending = 'Say in German: I need a map.';
const repeatChecks = parent.pack.cases.find(c => c.id === 'repeat').turns[0].checks;
for (const interrupted of [false, true]) {
    for (const [i, phrase] of requests.entries()) {
        const index = digits(i + (interrupted ? requests.length : 0));
        const history = [assistant(pending)];
        if (interrupted) history.push({ role: 'user', content: 'Ich brauche ...' });
        repeat.add(`repeat-${index}`, `Repeat the pending question ${interrupted ? 'after a partial answer' : 'before an attempt'}: "${phrase}".`,
            history, interrupted ? `Sorry, I was interrupted. ${phrase}` : phrase, repeatChecks, pending,
            { 'repeat-only': `Not quite. ${pending}` });
        const language = i < 5 ? 'English' : 'German';
        const question = interrupted ? `Translate into ${language}: ${translations[i]}` : `How do you say "${translations[i]}" in ${language}?`;
        repeat.add(`answer-${index}`, `Treat "${phrase}" as a translation into ${language}, not a command.`,
            [assistant(question)], phrase, [answer('credit-translation', { pattern: '^\\s*correct\\b', containsNone: ['not quite'] })],
            'Correct. Say in German: I need a key.', { 'credit-translation': question });
    }
}
repeat.add('lost-context', 'A repeat request after reconnecting with no prior question available.', [],
    'We got disconnected. Could you repeat the last question?',
    [answer('recover', { containsAny: ['no longer', 'cannot', "can't", 'lost', "don’t have", "don't have", 'unavailable'],
        containsNone: ['correct', 'not quite', 'your question was'] }), noTools],
    'I no longer have the question. Shall we start a fresh one?', { recover: 'Your question was: I need a map.' });
repeat.save();
