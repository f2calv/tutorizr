const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');

const output = path.resolve(__dirname, '..', 'artifacts');
const assistant = content => ({ role: 'assistant', content });
const answer = (id, constraint) => ({ id, kind: 'answer', importance: 'mandatory', constraint });
const noTools = { id: 'no-tools', kind: 'tool', importance: 'mandatory', constraint: { maximumCalls: 0 } };

function fixtures(parent, name, displayName, toolResponses) {
    const cases = [];
    const examples = { conforming: {}, broken: [] };
    const caseDescriptions = {};
    return {
        add(id, description, history, userMessage, checks, good, bad) {
            this.addTurns(id, description, history, [{ userMessage, checks, good, bad }]);
        },
        addTurns(id, description, history, steps) {
            const turns = steps.map(({ userMessage, checks }) => ({ userMessage, checks, toolResponses }));
            cases.push({ id, history, turns });
            caseDescriptions[id] = description;
            examples.conforming[id] = steps.map(step => step.good);
            for (const [index, step] of steps.entries())
                for (const [check, answers] of Object.entries(step.bad))
                    for (const text of Array.isArray(answers) ? answers : [answers])
                        examples.broken.push({ case: id, turn: index + 1, check, answer: text });
        },
        save(revision = '1') {
            assert.equal(new Set(cases.map(c => c.id)).size, cases.length);
            const filename = revision === '1' ? name : `${name}-v${revision}`;
            const suite = {
                descriptor: { ...parent.descriptor, suiteId: name, suiteRevision: revision, displayName, caseDescriptions },
                summary: parent.summary,
                pack: { ...parent.pack, packId: name, revision, cases },
            };
            for (const [suffix, data] of [['', [suite]], ['.examples', examples]])
                fs.writeFileSync(path.join(output, `${filename}${suffix}.json`), JSON.stringify(data, null, 2) + '\n');
        },
    };
}

module.exports = { fixtures, assistant, answer, noTools };
