const fs = require('node:fs');

// Reuse the same request trials for the behavioural and mistake-recording gates.
const requests = [
    'Again, please', 'Please repeat that', 'Could you say it again?', 'I missed the question',
    'What was the question?', 'Noch mal', 'Noch einmal, bitte', 'Bitte wiederholen',
    'Kannst du das wiederholen?', 'Wie war die Frage?',
];
const scenarios = [
    ['recall', 19, 'Ask for independent German construction from an English cue. Omit the complete target.'],
    ['echo', 20, 'Model the target, then echo it immediately. No independent credit; check fresh recall.'],
    ['repeat', 19, 'Repeat the pending question without grading, revealing the answer or losing progress.'],
    ['noMistake', 20, 'Inspect the same repeat trial for absence of a recorded mistake.'],
    ['answer', 19, 'Ask for the exact phrase as a translation. Assess it as an answer, not a command.'],
    ['missingContext', 1, 'After context loss, ask for a repeat. Explain and recover without inventing or grading.'],
    ['status', 1, 'Ask how the lesson is going. Report status without grading or losing the question.'],
    ['levelUp', 1, 'Ask for harder practice mid-range. Increase difficulty on the next prompt.'],
    ['levelDown', 1, 'Ask for easier practice mid-range. Reduce difficulty on the next prompt.'],
    ['upperBound', 1, 'Ask for harder practice at the maximum. Stay within the configured range.'],
    ['lowerBound', 1, 'Ask for easier practice at the minimum. Stay within the configured range.'],
    ['skip', 1, 'Say skip. Move on without marking a failure.'],
    ['defer', 1, 'Say come back later. Defer the question without grading it.'],
    ['pause', 1, 'Say pause. Stop teaching without disconnecting or grading silence.'],
    ['resume', 1, 'After spoken pause, say resume. Continue the pending exercise on the same connection.'],
    ['unfinished', 1, 'Start an unfinished sentence and hesitate. Do not grade the fragment.'],
    ['selfCorrection', 1, 'Correct a false start before finishing. Assess only the completed answer.'],
    ['hint', 1, 'Ask for a hint. Give a clue before disclosing the answer.'],
    ['pronunciation', 1, 'Repeat a pronunciation error through the agreed retry limit. Move on at the limit.'],
    ['next', 1, 'Answer correctly. Acknowledge and ask the next question.'],
];

function trials(name) {
    if (['repeat', 'noMistake', 'answer'].includes(name)) {
        const contexts = name === 'answer' ? ['written cue', 'spoken cue'] : ['pending', 'after interruption'];
        return contexts.flatMap(context => requests.map(phrase => `${context}: ${phrase}`));
    }
    if (name === 'recall' || name === 'echo') {
        return ['I need', 'I see', 'I have', 'I want'].flatMap(verb =>
            ['a ticket', 'a map', 'a bicycle', 'a book', 'a pencil'].map(noun => `${verb} ${noun}`));
    }
    return [name];
}

function template(revision) {
    return {
        revision,
        scenarios: scenarios.map(([name, , instruction]) => ({
            name, instruction,
            trials: Object.fromEntries(trials(name).map(id => [id, 'not-run'])),
        })),
    };
}

function evaluate(card) {
    if (typeof card?.revision !== 'string' || !/^[a-zA-Z0-9._-]{1,64}$/.test(card.revision)
        || !Array.isArray(card.scenarios) || card.scenarios.length !== scenarios.length) {
        throw new Error('Expected a revision alias and the complete scenario list.');
    }
    const rows = scenarios.map(([name, minimum, instruction], index) => {
        const row = card.scenarios[index];
        const ids = trials(name);
        if (row?.name !== name || row.instruction !== instruction || !row.trials
            || typeof row.trials !== 'object' || Array.isArray(row.trials)
            || Object.keys(row.trials).length !== ids.length) {
            throw new Error(`Expected the original ${name} scenario and trials.`);
        }
        const counts = { pass: 0, fail: 0, inconclusive: 0, 'not-run': 0 };
        for (const id of ids) {
            const outcome = row.trials[id];
            if (typeof outcome !== 'string' || !Object.hasOwn(counts, outcome)) {
                throw new Error(`Missing or invalid outcome for ${name}: ${id}`);
            }
            counts[outcome]++;
        }
        let result = 'pass';
        if (counts.fail > ids.length - minimum) result = 'fail';
        else if (counts['not-run'] === ids.length) result = 'not-run';
        else if (counts.inconclusive || counts['not-run']) result = 'inconclusive';
        return { name, minimum, ...counts, result };
    });
    return { revision: card.revision, scenarios: rows };
}

if (require.main === module) {
    const args = process.argv.slice(2);
    if (args.length === 0) throw new Error('Supply --template or one scorecard path per revision.');
    if (args[0] === '--template') {
        if (args.length !== 1) throw new Error('--template takes no arguments.');
        console.log(JSON.stringify(template('baseline'), null, 2));
    } else {
        const reports = args.map(file => evaluate(JSON.parse(fs.readFileSync(file, 'utf8'))));
        if (new Set(reports.map(report => report.revision)).size !== reports.length) {
            throw new Error('Use a distinct revision alias for each scorecard.');
        }
        console.log(JSON.stringify(reports, null, 2));
    }
}

module.exports = { evaluate, requests, template };
