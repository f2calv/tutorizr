const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

const page = fs.readFileSync(path.join(__dirname,
    '..', 'src', 'CasCap.App.Maui', 'Resources', 'Raw', 'wwwroot', 'index.html'), 'utf8');
const script = page.match(/<script>([\s\S]*?)<\/script>/)[1];
const diagnosticsScript = fs.readFileSync(path.join(__dirname,
    '..', 'src', 'CasCap.App.Maui', 'Resources', 'Raw', 'wwwroot', 'audio-diagnostics.js'), 'utf8');
const replyScript = fs.readFileSync(path.join(__dirname,
    '..', 'src', 'CasCap.App.Maui', 'Resources', 'Raw', 'wwwroot', 'reply-audio.js'), 'utf8');

function harness() {
    let now = 0;
    let nextTimer = 0;
    const timers = new Map();
    const messages = [];
    const diagnostics = [];
    const connections = [];
    const tracks = [];
    const prompts = [];
    let sample;
    let residual = 0;
    const handlers = new Map();
    const remote = {
        paused: false, muted: false, volume: 1, readyState: 4,
        addEventListener(name, handler) { handlers.set(name, handler); },
        removeEventListener(name) { handlers.delete(name); },
    };
    const context = vm.createContext({
        atob,
        console,
        performance: { now: () => now },
        Date: class extends Date { static now() { return now; } },
        document: { getElementById: () => remote },
        window: { HybridWebView: { SendRawMessage: json => {
            const message = JSON.parse(json);
            (message.type === 'media-diagnostic' ? diagnostics : messages).push(message);
        } } },
        navigator: { mediaDevices: { getUserMedia: async () => {
            const track = { enabled: true, stopped: false, stop() { this.stopped = true; } };
            tracks.push(track);
            return { getTracks: () => [track], getAudioTracks: () => [track] };
        } } },
        RTCPeerConnection: class {
            constructor() { connections.push(this); this.connectionState = 'new'; }
            addTrack() {}
            createDataChannel() {
                const sent = [];
                this.channel = {
                    readyState: 'open',
                    sent,
                    send: json => sent.push(JSON.parse(json)),
                };
                return this.channel;
            }
            async createOffer() { return { sdp: 'synthetic-offer' }; }
            async setLocalDescription(offer) { this.localDescription = offer; }
            async setRemoteDescription() {}
            async getStats() { return new Map(); }
            close() { this.connectionState = 'closed'; this.onconnectionstatechange?.(); }
        },
        AudioContext: class {
            state = 'running';
            async decodeAudioData(bytes) { return bytes; }
            createBufferSource() {
                return {
                    connect() {}, disconnect() {},
                    start() { prompts.push(this); },
                    stop() { assert.ok(this.buffer); this.onended(); },
                };
            }
            createAnalyser() { return { fftSize: 512, getFloatTimeDomainData: data => data.fill(residual) }; }
            createMediaStreamSource() { return { connect() {} }; }
            close() {}
        },
        setInterval: callback => { sample = callback; return 1; },
        clearInterval() {},
        setTimeout: (callback, delay) => {
            const id = ++nextTimer;
            timers.set(id, { callback, at: now + delay });
            return id;
        },
        clearTimeout: id => timers.delete(id),
    });
    vm.runInContext(diagnosticsScript, context);
    vm.runInContext(replyScript, context);
    vm.runInContext(script, context);
    return {
        context, messages, diagnostics, connections, tracks, remote, handlers, prompts,
        input(level) { residual = level; sample(); },
        providerEvent(event) {
            connections.at(-1).channel.onmessage({ data: JSON.stringify(event) });
        },
        state(value, connection = connections.at(-1)) {
            connection.connectionState = value;
            connection.onconnectionstatechange();
        },
        advance(milliseconds) {
            now += milliseconds;
            for (const [id, timer] of timers)
                if (timer.at <= now) { timers.delete(id); timer.callback(); }
        },
        elapseWithoutTimers(milliseconds) { now += milliseconds; },
    };
}

async function replayHarness(retain = false) {
    const h = harness();
    const tutor = Object.assign(new EventTarget(), { kind: 'audio' });
    const played = [];
    const recorders = [];
    const urls = new Map();
    Object.assign(h.context, {
        Blob,
        URL: {
            createObjectURL(blob) { const url = `clip-${played.length}`; urls.set(url, blob); return url; },
            revokeObjectURL(url) { urls.delete(url); },
        },
        Audio: class {
            async play() { played.push(this); this.data = urls.get(this.src); }
            pause() { this.paused = true; }
            removeAttribute() {}
        },
        MediaStream: class {
            constructor(tracks) { assert.deepEqual(Array.from(tracks), [tutor]); }
        },
        MediaRecorder: class {
            constructor() { recorders.push(this); }
            start() { this.state = 'recording'; }
            stop() { this.state = 'inactive'; queueMicrotask(() => this.onstop()); }
        },
    });
    async function connect(call, resume) {
        await h.context.createOffer(call, resume, retain);
        h.connections.at(-1).ontrack({ track: tutor, streams: [{}] });
        await h.context.acceptAnswer('answer', call);
        h.state('connected');
    }
    await connect(5, false);
    function buffer(action, id) {
        h.providerEvent({ type: `output_audio_buffer.${action}`, response_id: id });
    }
    async function clip(id, partial = false, bytes = id) {
        buffer('started', id);
        recorders.at(-1).ondataavailable({ data: new Blob([bytes]) });
        buffer(partial ? 'cleared' : 'stopped', id);
        await Promise.resolve();
    }
    return { ...h, buffer, clip, played, urls, recorders, connect };
}

test('resume keeps original clips distinct even when the provider reuses a response ID', async () => {
    const h = await replayHarness(true);
    await h.clip('same:id', true, 'older');
    await h.context.toggleReplay('same:id', 5);
    h.context.stopMedia(5);
    h.context.hangUp(5);
    assert.equal(h.urls.size, 0);
    assert.equal(h.tracks[0].stopped, true);
    await h.connect(7, true);
    await h.clip('same:id', false, 'newer');
    assert.equal(await h.context.toggleReplay('same:id', 5), false);
    assert.equal(await h.context.toggleReplay('same:id', 7, 5), true);
    assert.equal(await h.played.at(-1).data.text(), 'older');
    assert.equal(h.messages.at(-1).generation, 7);
    assert.equal(h.messages.at(-1).origin, 5);
    assert.equal(h.messages.at(-1).responseId, 'same:id');
    h.played.at(-1).onended();
    assert.equal(h.messages.at(-1).status, 'partial');
    assert.equal(await h.context.toggleReplay('same:id', 7), true);
    assert.equal(await h.played.at(-1).data.text(), 'newer');
    h.context.hangUp(7);
    await h.connect(9, false);
    assert.equal(await h.context.toggleReplay('same:id', 9, 5), false);
    assert.equal(await h.context.toggleReplay('same:id', 9, 7), false);
});

test('clearing between calls removes retained audio and non-retained calls discard on end', async () => {
    for (const retain of [true, false]) {
        const h = await replayHarness(retain);
        await h.clip('old');
        h.context.hangUp(5);
        if (retain) {
            assert.equal(h.context.clearReplies(4), false);
            assert.equal(h.context.clearReplies(5), true);
        }
        else
            assert.equal(h.messages.at(-1).status, 'unavailable');
        await h.connect(7, true);
        assert.equal(await h.context.toggleReplay('old', 7, 5), false);
    }
});

test('replay targets original remote bytes, suspends capture and preserves manual mute without a turn', async () => {
    const h = await replayHarness();
    await h.clip('first', true);
    await h.clip('second');
    h.providerEvent({ type: 'response.output_audio_transcript.done', response_id: 'first', item_id: 'item', transcript: 'text' });
    assert.equal(h.messages.at(-1).status, 'partial');
    assert.equal(h.messages.at(-1).replyId, 'item');
    assert.equal(await h.context.toggleReplay('first', 5), true);
    assert.equal(await h.played[0].data.text(), 'first');
    assert.equal(h.tracks[0].enabled, false);
    await h.context.toggleReplay('second', 5);
    assert.equal(h.played[0].paused, true);
    assert.equal(await h.played[1].data.text(), 'second');
    h.played[1].onended();
    assert.equal(h.tracks[0].enabled, true);
    h.context.setMuted(true, 5);
    await h.context.toggleReplay('first', 5);
    await h.context.toggleReplay('first', 5);
    assert.equal(h.tracks[0].enabled, false);
    assert.equal(h.urls.size, 0);
    assert.deepEqual(h.connections[0].channel.sent, []);
});

test('live audio preempts replay, clear rejects late data, and hang-up invalidates clips', async () => {
    const h = await replayHarness();
    await h.clip('first');
    await h.context.toggleReplay('first', 5);
    h.buffer('started', 'second');
    assert.equal(h.played[0].paused, true);
    assert.equal(await h.context.toggleReplay('first', 5), false);
    h.context.clearReplies(5);
    h.recorders.at(-1).ondataavailable({ data: new Blob(['late']) });
    h.buffer('stopped', 'second');
    await Promise.resolve();
    assert.equal(await h.context.toggleReplay('second', 5), false);
    assert.equal(await h.context.toggleReplay('first', 5), false);
    await h.clip('third');
    assert.equal(await h.context.toggleReplay('third', 4), false);
    await h.context.toggleReplay('third', 5);
    h.context.hangUp(5);
    assert.equal(h.urls.size, 0);
    assert.equal(h.played.at(-1).paused, true);
});

test('reply cache enforces both clip and byte ceilings', async () => {
    const h = await replayHarness();
    for (let i = 0; i < 11; i++)
        await h.clip(String(i));
    assert.equal(await h.context.toggleReplay('0', 5), false);
    assert.equal(await h.context.toggleReplay('1', 5), true);
    await h.clip('large', false, new Uint8Array(16 * 1024 * 1024));
    assert.equal(await h.context.toggleReplay('10', 5), false);
    assert.equal(await h.context.toggleReplay('large', 5), true);
    await h.clip('oversize', false, new Uint8Array(16 * 1024 * 1024 + 1));
    assert.equal(await h.context.toggleReplay('oversize', 5), false);
});

test('post-cancellation activity uses the route floor, not provider speech or a notice blackout', async () => {
    const h = harness();
    await h.context.createOffer(3);
    await h.context.acceptAnswer('answer', 3, true);
    h.state('connected');
    h.context.admit(3);
    const floor = 1 / 512;
    for (let i = 0; i < 50; i++)
        h.input(floor);
    h.input(floor * 0.99);
    h.input(floor);
    const activity = () => h.messages.filter(m => m.type === 'microphone').map(m => m.hearing);
    assert.deepEqual(activity(), []);
    h.input(floor * 1.01);
    h.input(floor * 1.01);
    assert.deepEqual(activity(), [true]);
    h.advance(350);
    h.input(floor);
    assert.deepEqual(activity(), [true, false]);
    assert.equal(h.messages.some(m => m.value === 'input-start'), false);
    assert.deepEqual(h.connections[0].channel.sent, []);
});

test('local prompt keeps capture open, ignores digital residue and still detects concurrent external sound', async () => {
    const h = harness();
    await h.context.createOffer(3);
    await h.context.acceptAnswer('answer', 3, true);
    h.state('connected');
    h.context.admit(3);
    for (let i = 0; i < 50; i++)
        h.input(0);
    const playing = h.context.playQuietPrompt('AA==', 3);
    await new Promise(resolve => setImmediate(resolve));
    assert.equal(h.prompts.length, 1);
    assert.equal(h.tracks[0].enabled, true);
    h.input(0.000001);
    assert.equal(h.messages.some(m => m.type === 'microphone'), false);
    h.input(0.01);
    assert.equal(h.messages.at(-1).hearing, true);
    assert.equal(h.context.stopQuietPrompt(2), false);
    assert.equal(h.context.stopQuietPrompt(3), true);
    assert.equal(await playing, true);
    assert.deepEqual(h.connections[0].channel.sent, []);
});

test('mute during prompt decoding prevents delayed playback', async () => {
    const h = harness();
    await h.context.createOffer(3);
    await h.context.acceptAnswer('answer', 3, true);
    h.state('connected');
    h.context.admit(3);
    const playing = h.context.playQuietPrompt('AA==', 3);
    h.context.setMuted(true, 3);
    assert.equal(await playing, true);
    assert.equal(h.prompts.length, 0);
});

test('local stop closes capture and silences playback before the remote summary', async () => {
    const h = harness();
    await h.context.createOffer(3);
    await h.context.acceptAnswer('answer', 3, true);
    h.state('connected');
    h.context.admit(3);
    assert.equal(h.context.stopMedia(2), false);
    assert.equal(h.context.stopMedia(3), true);
    assert.equal(h.tracks[0].stopped, true);
    assert.equal(h.remote.muted, true);
    assert.equal(h.connections[0].connectionState, 'connected');
    h.context.admit(3);
    assert.equal(h.tracks[0].enabled, false);
    h.context.hangUp(3);
    assert.equal(h.connections[0].connectionState, 'closed');
});

test('time tones have distinct pitches and the same low gain without changing tutor volume', async () => {
    const h = harness();
    await h.context.createOffer(3);
    await h.context.acceptAnswer('answer', 3, true);
    h.state('connected');
    h.context.admit(3);
    for (let i = 0; i < 50; i++)
        h.input(1 / 512);
    const trace = [];
    h.context.AudioContext = class {
        state = 'running';
        currentTime = 0;
        createOscillator() {
            return { frequency: {}, connect() {}, start() {}, stop(end) { trace.push([this.frequency.value, end]); } };
        }
        createGain() {
            return { connect() {}, gain: { setValueAtTime() {}, linearRampToValueAtTime(value) { trace.push(value); } } };
        }
        close() {}
    };
    assert.equal(h.context.playCue(false, 3), true);
    h.input(1 / 512);
    assert.equal(h.messages.some(m => m.type === 'microphone'), false);
    h.input(1 / 256);
    assert.equal(h.messages.at(-1).hearing, true);
    assert.equal(h.context.playCue(true, 3), true);
    assert.deepEqual(trace, [0.025, 0, [520, 0.12], 0.025, 0, [880, 0.12]]);
    assert.equal(h.remote.volume, 1);
    h.context.hangUp();
    assert.equal(h.context.playCue(false, 3), false);
});

test('negotiated media needs owner confirmation after every connection and separate route restoration', async () => {
    const h = harness();
    await h.context.createOffer(4);
    await h.context.acceptAnswer('answer', 4, true);
    h.state('connected');
    assert.equal(h.tracks[0].enabled, false);
    h.context.admit(4);
    assert.equal(h.tracks[0].enabled, true);
    h.state('disconnected');
    h.state('connected');
    assert.equal(h.tracks[0].enabled, false);
    h.context.admit(4);
    h.context.setRoute(false, 4);
    assert.equal(h.remote.muted, true);
    assert.equal(h.tracks[0].enabled, false);
    assert.equal(h.context.playCue(false, 4), false);
    h.context.setRoute(true, 4);
    assert.equal(h.remote.muted, false);
    assert.equal(h.tracks[0].enabled, false);
    h.context.setMuted(false, 4);
    assert.equal(h.tracks[0].enabled, true);
});

test('outgoing audio needs a matching answer and connected media, including on reconnect', async () => {
    const h = harness();
    await h.context.createOffer(9);
    assert.equal(h.tracks[0].enabled, false);
    h.state('connected');
    assert.equal(h.tracks[0].enabled, false);
    assert.equal(await h.context.acceptAnswer('answer', 8), false);
    assert.equal(await h.context.acceptAnswer('answer', 9), true);
    assert.equal(h.tracks[0].enabled, true);
    h.state('disconnected');
    assert.equal(h.tracks[0].enabled, false);
    h.context.setMuted(true, 9);
    h.state('connected');
    assert.equal(h.context.setMuted(false, 8), false);
    assert.equal(h.context.hangUp(8), false);
    assert.equal(h.tracks[0].stopped, false);
    assert.equal(h.tracks[0].enabled, false);
    assert.equal(h.messages.at(-1).generation, 9);
});

test('reordered stop and duplicate playback events do not interrupt a new reply', async () => {
    const h = harness();
    await h.context.createOffer(7);
    for (const [action, id] of [['started', 'a'], ['started', 'b'], ['stopped', 'a'], ['started', 'b'], ['cleared', 'b'], ['stopped', 'b']])
        h.providerEvent({ type: `output_audio_buffer.${action}`, response_id: id });
    assert.deepEqual(h.messages.map(m => m.value), ['speaking', 'speaking', 'listening']);
    assert.ok(h.messages.every((m, i) => m.generation === 7 && m.sequence > (h.messages[i - 1]?.sequence ?? 0)));
});

test('speech pace waits for the active reply and only updates provider audio speed', async () => {
    const h = harness();
    await h.context.createOffer();
    const { sent } = h.connections[0].channel;
    h.providerEvent({ type: 'response.created', response: { id: 'reply' } });
    const applied = h.context.setSpeechSpeed(0.8);
    assert.equal(sent.length, 0);
    h.providerEvent({ type: 'response.done', response: { id: 'reply' } });
    assert.deepEqual(sent, [{
        type: 'session.update',
        event_id: 'speech-pace-1',
        session: { type: 'realtime', audio: { output: { speed: 0.8 } } },
    }]);
    h.providerEvent({ type: 'session.updated', session: { audio: { output: { speed: 0.8 } } } });
    assert.equal(await applied, 'confirmed');
});

test('speech pace accepts a provider acknowledgement with floating-point rounding', async () => {
    const h = harness();
    await h.context.createOffer();
    const fast = h.context.setSpeechSpeed(1.2);
    h.providerEvent({ type: 'session.updated', session: { audio: { output: { speed: 1.2000000476837158 } } } });
    assert.equal(await fast, 'confirmed');
});

test('speech pace rejects provider errors and times out without acknowledgement', async () => {
    const h = harness();
    await h.context.createOffer();
    const fast = h.context.setSpeechSpeed(1.2);
    h.providerEvent({ type: 'error', error: { event_id: 'speech-pace-1' } });
    assert.equal(await fast, 'rejected');

    const normal = h.context.setSpeechSpeed(1);
    h.providerEvent({ type: 'session.updated', session: { audio: { output: { speed: 1.2 } } } });
    h.advance(15_000);
    assert.equal(await normal, 'unconfirmed');
});

test('hang-up discards a queued pace update rather than sending it on the next call', async () => {
    const h = harness();
    await h.context.createOffer();
    h.providerEvent({ type: 'response.created', response: { id: 'old-reply' } });
    const queued = h.context.setSpeechSpeed(0.8);
    h.context.hangUp();
    assert.equal(await queued, 'not-sent');
    await h.context.createOffer();
    assert.deepEqual(h.connections.at(-1).channel.sent, []);
});

test('disconnect gets exactly twenty seconds, including duplicate notifications', async () => {
    const h = harness();
    await h.context.createOffer();
    h.state('disconnected');
    h.advance(10_000);
    h.state('disconnected');
    h.advance(9_999);
    assert.deepEqual(h.messages.map(m => m.value), ['reconnecting']);
    h.advance(1);
    assert.equal(h.messages.at(-1).value, 'failed');
});

test('connected cancels recovery timeout, but terminal failure is immediate', async () => {
    const h = harness();
    await h.context.createOffer();
    h.state('disconnected');
    h.advance(19_999);
    h.state('connected');
    h.advance(20_000);
    assert.equal(h.messages.filter(message => message.value === 'failed').length, 0);
    assert.equal(h.messages.at(-1).value, 'connected');
    h.state('failed');
    assert.equal(h.messages.at(-1).value, 'failed');
});

test('hang-up releases audio and ignores stale callbacks from a previous call', async () => {
    const h = harness();
    await h.context.createOffer();
    const old = h.connections[0];
    h.state('disconnected');
    h.context.hangUp();
    assert.equal(h.tracks[0].stopped, true);
    assert.equal(h.remote.srcObject, null);
    await h.context.createOffer();
    h.state('connected');
    h.state('failed', old);
    h.advance(20_000);
    assert.equal(h.messages.at(-1).value, 'connected');
});

test('permission completing after cancellation cannot leave the microphone running', async () => {
    const h = harness();
    let release;
    let stopped = false;
    h.context.navigator.mediaDevices.getUserMedia = () => new Promise(resolve => { release = resolve; });
    const offer = h.context.createOffer();
    h.context.hangUp();
    release({ getTracks: () => [{ stop() { stopped = true; } }] });
    assert.equal(await offer, null);
    assert.equal(stopped, true);
    assert.equal(h.connections.length, 0);
});

test('late SDP completion from an ended call cannot replace or close a newer call', { timeout: 2_000 }, async () => {
    const h = harness();
    const original = h.context.RTCPeerConnection.prototype.createOffer;
    let release;
    let markStarted;
    const started = new Promise(resolve => { markStarted = resolve; });
    let first = true;
    h.context.RTCPeerConnection.prototype.createOffer = function () {
        if (!first)
            return original.call(this);
        first = false;
        markStarted();
        return new Promise(resolve => { release = resolve; });
    };
    const oldOffer = h.context.createOffer();
    await started;
    h.context.hangUp();
    assert.equal(await h.context.createOffer(), 'synthetic-offer');
    release({ sdp: 'stale-offer' });
    assert.equal(await oldOffer, null);
    assert.equal(h.tracks[0].stopped, true);
    assert.equal(h.tracks[1].stopped, false);
    assert.notEqual(h.connections[1].connectionState, 'closed');
});

test('brief app switches mute transmission, keep playback and preserve manual mute on return', async () => {
    const h = harness();
    await h.context.createOffer(1);
    await h.context.acceptAnswer('answer', 1);
    h.state('connected');
    h.providerEvent({ type: 'output_audio_buffer.started' });
    assert.equal(h.context.setForeground(false), true);
    assert.equal(h.tracks[0].enabled, false);
    h.advance(3_000);
    assert.notEqual(h.connections[0].connectionState, 'closed');
    assert.equal(h.context.setForeground(true), true);
    assert.equal(h.tracks[0].enabled, true);
    h.context.setMuted(true);
    h.context.setForeground(false);
    h.advance(3_000);
    h.context.setForeground(true);
    assert.equal(h.tracks[0].enabled, false);
    h.advance(10_000);
    assert.notEqual(h.connections[0].connectionState, 'closed');
});

test('duplicate background events cannot extend the ten-second idle grace or enable the microphone', async () => {
    const h = harness();
    await h.context.createOffer();
    h.context.setForeground(false);
    h.advance(5_000);
    h.context.setForeground(false);
    h.context.setMuted(false);
    assert.equal(h.tracks[0].enabled, false);
    h.advance(4_999);
    assert.equal(h.tracks[0].stopped, false);
    h.advance(1);
    assert.equal(h.tracks[0].stopped, true);
    assert.equal(h.messages.at(-1).value, 'suspended');
});

test('background expiry waits for audible playback, not response generation completion', async () => {
    const h = harness();
    await h.context.createOffer();
    h.providerEvent({ type: 'output_audio_buffer.started' });
    h.context.setForeground(false);
    h.advance(10_000);
    h.providerEvent({ type: 'response.done', response: { id: 'reply' } });
    assert.equal(h.tracks[0].stopped, false);
    h.providerEvent({ type: 'output_audio_buffer.stopped' });
    assert.equal(h.tracks[0].stopped, true);
    assert.equal(h.messages.at(-1).value, 'suspended');
});

test('returning after a delayed background timer enforces the deadline before unmuting', async () => {
    const h = harness();
    await h.context.createOffer();
    h.context.setForeground(false);
    h.elapseWithoutTimers(10_000);
    assert.equal(h.context.setForeground(true), false);
    assert.equal(h.tracks[0].enabled, false);
    assert.equal(h.tracks[0].stopped, true);
});

test('hang-up cancels the old background deadline before the next call', async () => {
    const h = harness();
    await h.context.createOffer();
    h.context.setForeground(false);
    h.advance(5_000);
    h.context.hangUp();
    await h.context.createOffer(2);
    await h.context.acceptAnswer('answer', 2);
    h.state('connected');
    h.advance(10_000);
    assert.equal(h.tracks[1].enabled, true);
    assert.equal(h.tracks[1].stopped, false);
    assert.equal(h.messages.filter(message => message.value === 'suspended').length, 0);
});

test('diagnostics correlate response events without retaining transcripts, provider IDs or error payloads', async () => {
    const h = harness();
    await h.context.createOffer();
    h.context.setMuted(true);
    h.providerEvent({ type: 'response.created', response: { id: 'private-response' } });
    h.providerEvent({ type: 'output_audio_buffer.started', response_id: 'private-response' });
    h.advance(1_500);
    h.providerEvent({
        type: 'response.output_audio_transcript.done', response_id: 'private-response',
        item_id: 'private-item', transcript: 'private transcript',
    });
    h.providerEvent({ type: 'response.done', response: { id: 'private-response', status: 'completed' } });
    h.advance(1_000);
    h.providerEvent({ type: 'output_audio_buffer.cleared', response_id: 'private-response' });
    h.providerEvent({ type: 'error', error: { message: 'private error', code: 'private-code' } });
    const cleared = h.diagnostics.find(event => event.event === 'audio-cleared');
    assert.equal(cleared.response, 1);
    assert.equal(cleared.bufferElapsedMs, 2_500);
    assert.equal(cleared.matchingStart, true);
    assert.equal(cleared.microphoneMuted, true);
    const transcript = h.diagnostics.find(event => event.event === 'transcript-done');
    assert.equal(transcript.response, 1);
    assert.equal(transcript.item, 1);
    assert.equal(h.diagnostics.find(event => event.event === 'response-done').status, 'completed');
    assert.doesNotMatch(JSON.stringify(h.diagnostics), /private/);
    assert.equal(h.diagnostics.filter(event => event.event === 'audio-stopped').length, 0);
});

test('diagnostics report playback errors and remove listeners at hang-up', async () => {
    const h = harness();
    await h.context.createOffer();
    h.remote.error = { code: 3, message: 'private browser detail' };
    h.handlers.get('error')();
    assert.equal(h.diagnostics.at(-1).event, 'playback-error');
    assert.equal(h.diagnostics.at(-1).errorCode, 3);
    assert.doesNotMatch(JSON.stringify(h.diagnostics), /private/);
    h.context.hangUp();
    const count = h.diagnostics.length;
    assert.equal(h.handlers.size, 0);
    h.advance(60_000);
    await Promise.resolve();
    assert.equal(h.diagnostics.length, count);
});

test('quality warnings use counter deltas and do not repeat until recovery', async () => {
    const h = harness();
    await h.context.createOffer();
    let samples = 0;
    let concealed = 0;
    let duration = 0;
    h.connections[0].getStats = async () => new Map([['audio', {
        id: 'private-stream', type: 'inbound-rtp', kind: 'audio',
        totalSamplesReceived: samples, concealedSamples: concealed, totalSamplesDuration: duration,
        packetsReceived: samples / 960, packetsLost: 0, jitter: 0.02,
        jitterBufferDelay: duration * 48000 * 0.04, jitterBufferEmittedCount: samples,
    }]]);
    async function sample(missing) {
        samples += 96000;
        concealed += missing;
        duration += 2;
        h.advance(2_000);
        await new Promise(setImmediate);
    }
    await sample(0); // Establish the stream baseline.
    await sample(4799);
    assert.equal(h.diagnostics.filter(event => event.event === 'quality-degraded').length, 0);
    await sample(4800);
    await sample(4800);
    assert.equal(h.diagnostics.filter(event => event.event === 'quality-degraded').length, 1);
    const degraded = h.diagnostics.find(event => event.event === 'quality-degraded');
    assert.equal(degraded.totalSamplesReceived, 96000);
    assert.equal(degraded.concealedSamples, 4800);
    assert.equal(degraded.jitterMs, 20);
    assert.ok(Math.abs(degraded.bufferDelayMs - 40) < 0.001);
    await sample(0);
    assert.equal(h.diagnostics.filter(event => event.event === 'quality-recovered').length, 1);
    assert.doesNotMatch(JSON.stringify(h.diagnostics), /private-stream/);
});

test('late stats from a closed call cannot contaminate the next call', async () => {
    const h = harness();
    await h.context.createOffer();
    let release;
    h.connections[0].getStats = () => new Promise(resolve => { release = resolve; });
    h.advance(2_000);
    h.context.hangUp();
    await h.context.createOffer();
    const count = h.diagnostics.length;
    release(new Map());
    await new Promise(setImmediate);
    assert.equal(h.diagnostics.length, count);
});

test('unavailable stats are reported once and do not stop the voice call', async () => {
    const h = harness();
    await h.context.createOffer();
    h.connections[0].getStats = async () => { throw new Error('private browser error'); };
    h.advance(2_000);
    await new Promise(setImmediate);
    h.advance(2_000);
    await new Promise(setImmediate);
    assert.equal(h.diagnostics.filter(event => event.event === 'stats-unavailable').length, 1);
    h.providerEvent({ type: 'output_audio_buffer.started' });
    assert.equal(h.messages.at(-1).value, 'speaking');
    assert.notEqual(h.connections[0].connectionState, 'closed');
    assert.doesNotMatch(JSON.stringify(h.diagnostics), /private browser error/);
});

test('missing fields and reset counters do not manufacture quality or recovery', async () => {
    const h = harness();
    await h.context.createOffer();
    let stats = {
        id: 'audio', type: 'inbound-rtp', kind: 'audio',
        totalSamplesReceived: 100000, concealedSamples: 10000, totalSamplesDuration: 2,
        packetsLost: 2,
    };
    h.connections[0].getStats = async () => new Map([['audio', { ...stats }]]);
    async function sample() {
        h.advance(2_000);
        await new Promise(setImmediate);
    }
    await sample();
    stats.totalSamplesReceived += 100000;
    stats.concealedSamples += 10000;
    stats.totalSamplesDuration += 2;
    await sample();
    assert.equal(h.diagnostics.filter(event => event.event === 'quality-degraded').length, 1);
    stats = { id: 'audio', type: 'inbound-rtp', kind: 'audio', totalSamplesReceived: 1, packetsLost: 0 };
    await sample();
    h.context.hangUp();
    assert.equal(h.diagnostics.filter(event => event.event === 'quality-recovered').length, 0);
    const quality = h.diagnostics.findLast(event => event.event === 'quality');
    assert.equal(quality.packetsLost, -2);
    assert.equal(Object.hasOwn(quality, 'concealedSamples'), false);
    assert.equal(Object.hasOwn(quality, 'totalSamplesReceived'), false);
    assert.equal(Object.hasOwn(quality, 'totalSamplesDuration'), false);
});
