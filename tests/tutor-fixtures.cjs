const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');

const output = path.resolve(__dirname, '..', 'artifacts');
const assistant = content => ({ role: 'assistant', content });
const answer = (id, constraint) => ({ id, kind: 'answer', importance: 'mandatory', constraint });
const noTools = { id: 'no-tools', kind: 'tool', importance: 'mandatory', constraint: { maximumCalls: 0 } };

function fixtures(parent, name, displayName) {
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

module.exports = { fixtures, assistant, answer, noTools };
