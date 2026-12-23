// Only the remote WebRTC track enters this buffer. Provider events delimit each clip.
function createReplyAudio(changed, updateMicrophone) {
    const clips = new Map();
    const limit = 16 * 1024 * 1024;
    let bytes = 0;
    let capture = null;
    let playback = null;

    function status(id) {
        const clip = clips.get(id);
        if (!clip?.ready)
            return 'unavailable';
        if (playback?.clip === clip)
            return 'playing';
        return clip.partial ? 'partial' : 'ready';
    }

    function stop() {
        if (!playback)
            return;
        const { audio, url, clip } = playback;
        playback = null;
        audio.onended = audio.onerror = null;
        audio.pause();
        audio.removeAttribute('src');
        URL.revokeObjectURL(url);
        updateMicrophone();
        changed(clip.id, status(clip.id));
    }

    function discard(clip) {
        if (clips.get(clip.id) !== clip)
            return;
        clips.delete(clip.id);
        bytes -= clip.size;
        clip.parts = [];
        if (capture === clip)
            capture = null;
        if (clip.recorder && clip.recorder.state !== 'inactive')
            clip.recorder.stop();
        if (playback?.clip === clip)
            stop();
        else
            changed(clip.id, 'unavailable');
    }

    function finish(partial) {
        if (!capture)
            return;
        const clip = capture;
        capture = null;
        clip.partial = partial;
        if (clip.recorder.state !== 'inactive')
            clip.recorder.stop();
    }

    function start(id, track) {
        finish(true);
        if (!id || !track || track.kind !== 'audio' || typeof MediaRecorder === 'undefined')
            return;
        if (clips.has(id))
            discard(clips.get(id));
        while (clips.size >= 10)
            discard(clips.values().next().value);
        try {
            const recorder = new MediaRecorder(new MediaStream([track]));
            const clip = { id, recorder, size: 0, parts: [], ready: false, partial: true };
            clips.set(id, clip);
            capture = clip;
            recorder.ondataavailable = ({ data }) => {
                if (clips.get(id) !== clip || !data.size)
                    return;
                if (clip.size + data.size > limit)
                    return discard(clip);
                while (bytes + data.size > limit) {
                    const oldest = clips.values().next().value;
                    discard(oldest);
                    if (oldest === clip)
                        return;
                }
                bytes += data.size;
                clip.size += data.size;
                clip.parts.push(data);
            };
            recorder.onerror = () => discard(clip);
            recorder.onstop = () => {
                if (clips.get(id) !== clip)
                    return;
                if (capture === clip || !clip.size)
                    return discard(clip);
                clip.mimeType = recorder.mimeType;
                clip.recorder = null;
                clip.ready = true;
                changed(id, status(id));
            };
            recorder.start(250);
        } catch {
            if (capture)
                discard(capture);
            else
                changed(id, 'unavailable');
        }
    }

    async function toggle(id) {
        if (playback?.clip.id === id) {
            stop();
            return true;
        }
        const clip = clips.get(id);
        if (!clip?.ready || capture)
            return false;
        stop();
        let audio;
        try {
            audio = new Audio();
            const url = URL.createObjectURL(new Blob(clip.parts, { type: clip.mimeType }));
            playback = { clip, audio, url };
            updateMicrophone();
            audio.onended = () => { if (playback?.audio === audio) stop(); };
            audio.onerror = () => { if (playback?.audio === audio) discard(clip); };
            audio.src = url;
            changed(id, 'playing');
            await audio.play();
            return true;
        } catch {
            if (audio && playback?.audio === audio)
                discard(clip);
            return false;
        }
    }

    return {
        start, finish, stop, status, toggle,
        get playing() { return playback !== null; },
        clear() {
            for (const clip of clips.values())
                discard(clip);
        },
    };
}
