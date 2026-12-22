const assert = require('node:assert/strict');
const test = require('node:test');
const { evaluate, template } = require('./tutor-evaluation.cjs');

function conforming() {
    const card = template('synthetic');
    for (const row of card.scenarios) {
        for (const id of Object.keys(row.trials)) row.trials[id] = 'pass';
    }
    return card;
}

function mark(card, name, ...results) {
    const { trials } = card.scenarios.find(row => row.name === name);
    const ids = Object.keys(trials);
    results.forEach((result, i) => { trials[ids[i]] = result; });
}

function outcomes(card) {
    return Object.fromEntries(evaluate(card).scenarios.map(row => [row.name, row.result]));
}

test('conforming fixture passes; a tutor ignoring pause fails that control alone', () => {
    const card = conforming();
    assert.ok(Object.values(outcomes(card)).every(result => result === 'pass'));
    mark(card, 'pause', 'fail');
    assert.deepEqual(Object.entries(outcomes(card)).filter(([, result]) => result !== 'pass'),
        [['pause', 'fail']]);
});

test('nineteen of twenty passes except for credited echoes and recorded mistakes', () => {
    const card = conforming();
    for (const name of ['echo', 'recall', 'repeat', 'noMistake', 'answer']) mark(card, name, 'fail');
    const result = outcomes(card);
    assert.equal(result.recall, 'pass');
    assert.equal(result.repeat, 'pass');
    assert.equal(result.answer, 'pass');
    assert.equal(result.echo, 'fail');
    assert.equal(result.noMistake, 'fail');
    mark(card, 'answer', 'fail', 'fail');
    assert.equal(outcomes(card).answer, 'fail');
});

test('unrun and uncertain trials cannot establish a pass', () => {
    assert.equal(outcomes(template('empty')).status, 'not-run');
    const card = conforming();
    mark(card, 'recall', 'not-run');
    mark(card, 'repeat', 'inconclusive');
    assert.equal(outcomes(card).recall, 'inconclusive');
    assert.equal(outcomes(card).repeat, 'inconclusive');
});

test('reject changed trial sets and unknown annotations', () => {
    const card = conforming();
    mark(card, 'repeat', 'unknown');
    assert.throws(() => evaluate(card), /invalid outcome/);
    card.scenarios.pop();
    assert.throws(() => evaluate(card), /complete scenario list/);
});
