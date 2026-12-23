const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const buildCorrectionRecall = require('./tutor-correction-recall.cjs');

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
