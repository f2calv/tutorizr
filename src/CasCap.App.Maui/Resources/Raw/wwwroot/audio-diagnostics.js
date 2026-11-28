// Measures transport and browser state, not whether sound reached the listener.
function createAudioDiagnostics(connection, remote, call, notify) {
    const started = performance.now();
    const responses = new Map();
    const items = new Map();
    const previousStats = new Map();
    const listeners = [];
    let nextResponse = 0;
    let nextItem = 0;
    let timer = null;
    let stopped = false;
    let audioStart = null;
    let audioResponse = 0;
    let latestQuality = null;
    let lastQualityReport = started;
    let degraded = false;
    let statsFailed = false;

    function emit(event, fields = {}) {
        if (!stopped)
            notify({
                type: 'media-diagnostic', event, call,
                elapsedMs: Math.round(performance.now() - started),
                microphoneMuted: manuallyMuted || !callForeground,
                ...fields,
            });
    }

    function responseNumber(id) {
        if (typeof id !== 'string')
            return 0;
        if (!responses.has(id)) {
            if (responses.size === 128)
                responses.delete(responses.keys().next().value);
            responses.set(id, ++nextResponse);
        }
        return responses.get(id);
    }

    function listen(target, name, handler) {
        target.addEventListener(name, handler);
        listeners.push(() => target.removeEventListener(name, handler));
    }

    function playback(event) {
        emit(`playback-${event}`, {
            paused: remote.paused, outputMuted: remote.muted,
            volume: remote.volume, readyState: remote.readyState,
            errorCode: remote.error?.code ?? 0,
        });
    }

    for (const name of ['playing', 'pause', 'waiting', 'stalled', 'ended', 'error'])
        listen(remote, name, () => playback(name));

    function provider(event) {
        const response = responseNumber(event.response_id ?? event.response?.id);
        switch (event.type) {
            case 'response.created':
                emit('response-created', { response });
                break;
            case 'response.done':
                emit('response-done', {
                    response,
                    status: ['completed', 'cancelled', 'failed', 'incomplete'].includes(event.response?.status)
                        ? event.response.status : 'unknown',
                });
                break;
            case 'response.output_audio_transcript.done':
                if (typeof event.item_id === 'string' && !items.has(event.item_id)) {
                    if (items.size === 128)
                        items.delete(items.keys().next().value);
                    items.set(event.item_id, ++nextItem);
                }
                emit('transcript-done', { response, item: items.get(event.item_id) ?? 0 });
                break;
            case 'output_audio_buffer.started':
                audioStart = performance.now();
                audioResponse = response;
                emit('audio-started', { response });
                break;
            case 'output_audio_buffer.stopped':
            case 'output_audio_buffer.cleared':
                emit(event.type.endsWith('cleared') ? 'audio-cleared' : 'audio-stopped', {
                    response,
                    bufferElapsedMs: audioStart === null ? 0 : Math.round(performance.now() - audioStart),
                    matchingStart: audioStart !== null && response === audioResponse,
                });
                audioStart = null;
                break;
            case 'input_audio_buffer.speech_started':
                emit('speech-started');
                break;
            case 'error':
                // Error messages and provider payloads can contain learner content.
                emit('provider-error');
                break;
        }
    }

    function track(track) {
        emit('track-attached', { trackMuted: track.muted, trackLive: track.readyState === 'live' });
        for (const name of ['mute', 'unmute', 'ended'])
            listen(track, name, () => emit(`track-${name}`, {
                trackMuted: track.muted, trackLive: track.readyState === 'live',
            }));
    }

    function delta(stats, previous, name) {
        const current = stats[name];
        if (!Number.isFinite(current) || !Number.isFinite(previous?.[name]))
            return null;
        const value = current - previous[name];
        return name === 'packetsLost' || value >= 0 ? value : null;
    }

    function quality(report) {
        const totals = {};
        let streams = 0;
        for (const stats of report.values()) {
            if (stats.type !== 'inbound-rtp' || (stats.kind ?? stats.mediaType) !== 'audio')
                continue;
            streams++;
            const previous = previousStats.get(stats.id);
            for (const name of ['packetsReceived', 'packetsLost', 'concealedSamples',
                'totalSamplesReceived', 'totalSamplesDuration']) {
                const value = delta(stats, previous, name);
                if (value !== null)
                    totals[name] = (totals[name] ?? 0) + value;
            }
            if (Number.isFinite(stats.jitter))
                totals.jitterMs = Math.max(totals.jitterMs ?? 0, stats.jitter * 1000);
            const delay = delta(stats, previous, 'jitterBufferDelay');
            const emitted = delta(stats, previous, 'jitterBufferEmittedCount');
            if (delay !== null && emitted > 0)
                totals.bufferDelayMs = Math.max(totals.bufferDelayMs ?? 0, delay / emitted * 1000);
            if (previousStats.size < 8 || previousStats.has(stats.id))
                previousStats.set(stats.id, stats);
        }
        return { streams, ...totals };
    }

    async function sample() {
        try {
            const report = await connection.getStats();
            if (stopped)
                return;
            const snapshot = quality(report);
            latestQuality = { ...snapshot, sampledAt: performance.now() };
            if (statsFailed) {
                emit('stats-recovered');
                statsFailed = false;
            }
            // A warning indicates concealed receive samples, not a proven audible cutoff.
            const comparable = snapshot.totalSamplesDuration >= 1 && snapshot.totalSamplesReceived > 0
                && Number.isFinite(snapshot.concealedSamples);
            const bad = comparable && snapshot.concealedSamples / snapshot.totalSamplesReceived >= 0.05;
            const changed = comparable && bad !== degraded;
            const reportDue = performance.now() - lastQualityReport >= 30_000;
            if (changed || reportDue) {
                emit(changed ? bad ? 'quality-degraded' : 'quality-recovered' : 'quality', snapshot);
                if (comparable)
                    degraded = bad;
                lastQualityReport = performance.now();
            }
        } catch {
            if (!stopped && !statsFailed) {
                emit('stats-unavailable');
                statsFailed = true;
            }
        } finally {
            if (!stopped)
                timer = setTimeout(sample, 2_000);
        }
    }

    emit('media-open');
    playback('snapshot');
    timer = setTimeout(sample, 2_000);
    return {
        provider, track, emit,
        stop() {
            if (stopped)
                return;
            if (latestQuality !== null) {
                const { sampledAt, ...fields } = latestQuality;
                emit('quality', { ...fields, sampleAgeMs: Math.round(performance.now() - sampledAt) });
            }
            emit('media-closed');
            stopped = true;
            clearTimeout(timer);
            listeners.forEach(remove => remove());
        },
    };
}
