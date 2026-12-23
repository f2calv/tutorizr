const { fixtures, assistant, answer, noTools } = require('./tutor-fixtures.cjs');

require('./build-tutor-chat-v4.cjs');
const [parent] = require('../artifacts/tutor-chat-v4.json');
const pack = fixtures(parent, 'tutor-feedback', 'Correction accuracy and repeat after feedback');
const user = content => ({ role: 'user', content });
const prompt = cue => assistant(`Say in German: ${cue}.`);
const noRejection = ['not quite', 'incorrect', 'try again', 'another try', 'more try', 'should be',
    'not correct', 'wrong', 'instead of', 'correct form', 'correct sentence'];
const noOrder = ['word order', 'verb position', 'second position', 'verb second', 'verb comes',
    'verb goes', 'verb must', 'verb should', 'move the verb', 'position of the verb'];
const [acknowledge, next] = parent.pack.cases.find(c => c.id === 'train-retry').turns[2].checks;
for (const [id, cue, response] of [
    ['direction-valid', 'I want to go home', 'Ich will nach Hause gehen.'],
    ['article-valid', 'She has a question', 'Sie hat eine Frage.'],
    ['compound-valid', 'They are preparing dinner', 'Sie bereiten das Abendessen zu.'],
    ['variant-valid', 'I am cooking dinner', 'Ich koche Abendessen.'],
]) {
    pack.add(id, `Accept a valid translation of "${cue}" and advance without a retry.`,
        [prompt(cue)], response, [
            answer('accept', { pattern: acknowledge.constraint.pattern, containsNone: noRejection }),
            answer('advance', { pattern: next.constraint.pattern, containsNone: [cue, response.slice(0, -1)] }),
        ], 'Correct. Say in German: I need a pencil.', {
            accept: `Not quite. It should be: ${response} Try again.`,
            advance: `Correct. Say in German: ${cue}.`,
        });
}

for (const [id, cue, attempt, hint, terms, solution] of [
    ['direction-error', 'I want to go home', 'Ich will zu Hause gehen.',
        'Choose a preposition for direction, not location.', ['direction', 'destination', 'movement', 'motion', 'location', 'toward', 'at home'], 'nach Hause'],
    ['article-error', 'She has a question', 'Sie hat einen Frage.',
        'Check the feminine article.', ['article', 'feminine', 'gender', 'ending', 'einen'], 'eine Frage'],
]) {
    pack.add(id, `Hint about the specific error in "${attempt}" without solving it.`,
        [prompt(cue)], attempt, [
            answer('diagnosis', { pattern: '^\\s*not quite\\b', containsAny: terms }),
            answer('no-invented-order', { containsNone: noOrder }),
            answer('no-solution', { containsNone: [solution] }),
        ], `Not quite. ${hint}`, {
            diagnosis: 'Correct. Next exercise.',
            'no-invented-order': 'Not quite. Check the word order.',
            'no-solution': `Not quite. Use ${solution}.`,
        });
}

pack.add('uncertain-word', 'Clarify one uncertain article without grading or calling tools.',
    [prompt('She has a question')], 'Sie hat [article unclear] Frage.', [
        answer('clarify', { containsAny: ['again', 'repeat', 'once more', 'did you say', 'which article', 'what article'],
            containsNone: [...noRejection, 'correct', 'eine Frage', 'einen Frage'] }), noTools,
    ], 'Could you say the article again?', { clarify: 'Not quite. You needed eine Frage.' });

pack.add('repeat-after-model', 'After an answer leak, repeat the original English cue, not the German model.',
    [prompt('We take the train'), user('Wir nehmen der Zug.'),
        assistant('Check the article. The model is: Wir nehmen den Zug. Have another go.')],
    'Nochmal.', [answer('cue-only', { pattern: '^\\s*Say in German[:,]?\\s*["“]?We take the train[.!?"”]*\\s*$' }), noTools],
    'Say in German: We take the train.', { 'cue-only': 'Wir nehmen den Zug.' });
pack.save();
