const fs = require('node:fs');
const path = require('node:path');

require('./build-tutor-chat-v3.cjs');
const output = path.resolve(__dirname, '..', 'artifacts');
const [suite] = require('../artifacts/tutor-chat-v3.json');
const { descriptor, pack } = suite;
descriptor.suiteRevision = pack.revision = '4';
// Only the instructions changed from the frozen reference.
pack.toolSurfaces['2026-12-23.1'] = pack.toolSurfaces['2026-12-21.5'];
fs.writeFileSync(path.join(output, 'tutor-chat-v4.json'), JSON.stringify([suite], null, 2) + '\n');
fs.copyFileSync(path.join(output, 'tutor-chat-v3.examples.json'), path.join(output, 'tutor-chat-v4.examples.json'));
