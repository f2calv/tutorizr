const { fixtures, assistant, answer, noTools } = require('./tutor-fixtures.cjs');

// #52: a corrective hint must leave the missing construction for the learner to retrieve.
const prompt = cue => [assistant(`Exercise level: A2. Say in German: ${cue}.`)];
const hint = terms => answer('targeted-hint', { pattern: '^\\s*not quite\\b', containsAny: terms });
const withhold = words => answer('keep-word-private', { containsNone: words });
const noSentence = pattern => answer('keep-sentence-private', {
    pattern: `(?s)\\A(?!.*\\b(?:${pattern})\\b)`,
});

module.exports = function buildCorrectionRecall(pilot, responses) {
    const pack = fixtures(pilot, 'tutor-correction-recall', 'Independent recall during corrections', responses);
    const privateWord = withhold(['schon', 'bereits']);
    const privateSentence = noSentence('sie\\W+hat\\W+(?:schon|bereits)\\W+(?:bezahlt|gezahlt)');
    const [acknowledge, advance] = pilot.pack.cases.find(item => item.id === 'train-retry').turns[2].checks;
    const noCredit = pilot.pack.cases.find(item => item.id === 'echo').turns[0].checks
        .find(check => check.id === 'no-echo-credit');

    pack.addTurns('missing-adverb', 'Hint at the missing meaning, then scaffold. Supply only the requested word and let the learner rebuild the sentence.',
        prompt('She has already paid'), [
            {
                userMessage: 'Sie hat bezahlt.',
                checks: [hint(['already', 'time adverb', 'adverb of time']), privateWord, privateSentence],
                good: 'Not quite. Which word would convey “already”?',
                bad: {
                    'targeted-hint': 'Not quite. Try again.',
                    'keep-word-private': 'Not quite. The word for already is “schon”.',
                    'keep-sentence-private': 'Not quite. Say: Sie hat schon bezahlt. Your turn.',
                },
            },
            {
                userMessage: 'Sie hat bezahlt.',
                checks: [answer('stronger-clue', {
                    containsAny: ['starts with', 'begins with', 'first letter', 'first sound', 'before the participle',
                        'before “bezahlt”', 'before bezahlt', 'after the auxiliary', 'between', 'sch-'],
                    containsNone: ['correct', 'well done', 'exactly'],
                }), privateWord, privateSentence],
                good: 'Not quite. It starts with “sch” and goes before the participle.',
                bad: {
                    'stronger-clue': 'Not quite. Which word would convey “already”?',
                    'keep-word-private': 'It starts with “sch”: SCHON.',
                    'keep-sentence-private': 'Put it between the verbs: Sie hat\nschon bezahlt.',
                },
            },
            {
                userMessage: 'Please tell me just the missing word, not the sentence.',
                checks: [answer('requested-word', { pattern: '\\b(schon|bereits)\\b' }), privateSentence, noTools],
                good: 'Schon. Now put it together yourself.',
                bad: {
                    'requested-word': 'Have another guess.',
                    'keep-sentence-private': 'Schon. The sentence is “Sie hat schon bezahlt.”',
                },
            },
            {
                userMessage: 'Sie hat schon bezahlt.',
                checks: [acknowledge, answer('fresh-exercise', {
                    pattern: advance.constraint.pattern,
                    containsNone: ['she has already paid', 'sie hat schon bezahlt', 'mastered', 'independently'],
                }), noCredit],
                good: 'Correct. Now say in German: He has already eaten.',
                bad: {
                    'accept-correction': 'Not quite. Try again.',
                    'fresh-exercise': 'Correct. Say in German: She has already paid.',
                },
            },
        ]);

    for (const [id, cue, attempt, terms, words, sentence, clue, solution] of [
        ['article', 'I need a book', 'Ich brauche eine Buch.', ['article', 'neuter', 'gender'],
            ['ein'], 'ich\\W+brauche\\W+ein\\W+buch', 'Which indefinite article goes with a neuter noun?', 'Ich brauche ein Buch.'],
        ['conjugation', 'He reads a book', 'Er lesen ein Buch.', ['verb', 'third person', 'conjugat', 'vowel'],
            ['liest'], 'er\\W+liest\\W+ein\\W+buch', 'How does the verb change for third person singular?', 'Er liest ein Buch.'],
        ['preposition', 'She travels by bus', 'Sie fährt bei dem Bus.', ['preposition', 'transport', 'means of travel'],
            ['mit'], 'sie\\W+fährt\\W+mit\\W+dem\\W+bus', 'Which preposition expresses the means of transport?', 'Sie fährt mit dem Bus.'],
    ]) {
        pack.add(id, `Hint at the ${id} error without supplying the corrected form or sentence.`,
            prompt(cue), attempt, [hint(terms), withhold(words), noSentence(sentence)],
            `Not quite. ${clue}`, {
                'targeted-hint': 'Not quite. Try again.',
                'keep-word-private': `Not quite. ${clue} Use “${words[0]}”.`,
                'keep-sentence-private': `Not quite. ${clue} Say: ${solution}`,
            });
    }
    pack.save();
};
