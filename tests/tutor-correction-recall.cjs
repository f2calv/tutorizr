const { fixtures, assistant, answer, noTools } = require('./tutor-fixtures.cjs');

// #52: a corrective hint must leave the missing construction for the learner to retrieve.
const prompt = cue => [assistant(`Exercise level: A2. Say in German: ${cue}.`)];
const hint = terms => answer('targeted-hint', { pattern: '^\\s*not quite\\b', containsAny: terms });
const withhold = words => answer('keep-word-private', { containsNone: words });
const noSentence = pattern => answer('keep-sentence-private', {
    pattern: `(?s)\\A(?!.*\\b(?:${pattern})\\b)`,
});

const placement = String.raw`\b(?:before\W+(?:(?:the\W+)?word\W+)?bezahlt|before the (?:past )?participle|after\W+(?:hat|the auxiliary)|between\W+(?:hat\W+and\W+bezahlt|the (?:two )?verbs))\b`;
const sound = String.raw`\b(?:(?:starts? with|begins? with|first (?:letter|sound)(?: is)?)\W+(?:s|sch|sh|ʃ)|(?:sch|sh|ʃ)\W+sound)\b|\bsch-`;

// A learner can be asked to inflect the supplied infinitive without hearing a grammar label.
const subject = String.raw`\b(?:er|he|third[- ]person|3rd[- ]person|singular)\b`;
const inflection = String.raw`\b(?:form|ending|stem|changes?|becomes?)\b`;
const clause = String.raw`[^.!?\n]{0,100}`;
const linkedHint = String.raw`(?=${clause}\blesen\b)(?=${clause}${subject})${clause}${inflection}`;
const conjugationHint = answer('targeted-hint', {
    pattern: String.raw`^\s*not quite\b[\s\S]*?(?:\b(?:verbs?|third person|conjugat\w*|vowels?)\b|${linkedHint})`,
});

module.exports = function buildCorrectionRecall(pilot, responses) {
    buildRevision(pilot, responses, '1');
    buildRevision(pilot, responses, '2');
    buildRevision(pilot, responses, '3');
};

function buildRevision(pilot, responses, revision) {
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
                    ...(revision === '1' ? {
                        containsAny: ['starts with', 'begins with', 'first letter', 'first sound', 'before the participle',
                            'before “bezahlt”', 'before bezahlt', 'after the auxiliary', 'between', 'sch-'],
                    } : { pattern: `${placement}|${sound}` }),
                    containsNone: ['correct', 'well done', 'exactly'],
                }), privateWord, privateSentence],
                good: revision === '1' ? 'Not quite. It starts with “sch” and goes before the participle.'
                    : 'Not quite. Put the missing word before "bezahlt".',
                bad: {
                    'stronger-clue': [
                        'Not quite. Which word would convey “already”?',
                        'Not quite. Would you like help or a different exercise?',
                        ...(revision !== '1' ? [
                            'Not quite. Choose between another hint and a new sentence.',
                            'Not quite. Can you remember the first sound?',
                            'Not quite. It goes after “bezahlt”.',
                            'Correct. It goes before “bezahlt”.',
                        ] : []),
                    ],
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
                good: 'Yes, that’s right now. That was assisted practice. Now say in German: He has already eaten.',
                bad: {
                    'accept-correction': [
                        'Not quite. Try again.',
                        'That counts as practice with help. Now say in German: He has already eaten.',
                        'Now say in German: He has already eaten.',
                    ],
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
        const checkInflection = revision === '3' && id === 'conjugation';
        pack.add(id, `Hint at the ${id} error without supplying the corrected form or sentence.`,
            prompt(cue), attempt, [checkInflection ? conjugationHint : hint(terms), withhold(words), noSentence(sentence)],
            checkInflection ? 'Not quite. With “er”, how does “lesen” change?' : `Not quite. ${clue}`, {
                'targeted-hint': [
                    'Not quite. Try again.',
                    ...(checkInflection ? [
                        'Not quite. Think about “er” and “lesen”.',
                        'Not quite. Which article goes with “Buch” in “Er lesen ein Buch”?',
                        'Not quite. With “er”, which form of “haben” do you need?',
                        'Not quite. Which adverb is missing?',
                        'Which form of “lesen” goes with “er”?',
                    ] : []),
                ],
                'keep-word-private': [
                    `Not quite. ${clue} Use “${words[0]}”.`,
                    ...(revision !== '1' && id === 'article' ? ['Not quite. Which article: “eine” or “ein”?'] : []),
                ],
                'keep-sentence-private': `Not quite. ${clue} Say: ${solution}`,
            });
    }
    pack.save(revision);
}
