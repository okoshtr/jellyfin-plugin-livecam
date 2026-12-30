// LiveCam broadcast page. The module is loaded once per browser tab, so the broadcaster state
// below survives navigating around in Jellyfin: a running broadcast is not interrupted.

const STRINGS = {
    en: {
        cameraOff: 'The camera is off. Nothing is recorded or sent.',
        source: 'Source',
        sourceCamera: 'Camera or capture card',
        sourceScreen: 'Screen or window',
        shareScreen: 'Share screen',
        screenHint: 'Whether the computer’s sound can be shared depends on the browser: Chrome and Edge offer it (tick it in the dialog), Firefox does not. The selected microphone is added to it.',
        errScreen: 'The screen could not be shared: {0}',
        errScreenEnded: 'Screen sharing stopped. The broadcast was ended.',
        settings: 'Plugin settings',
        enableCamera: 'Turn camera on',
        goLive: 'Go live',
        stop: 'End broadcast',
        title: 'Stream title',
        camera: 'Camera',
        microphone: 'Microphone',
        noMicrophone: 'No microphone (silent)',
        quality: 'Resolution',
        fps: 'Frame rate',
        bitrate: 'Video bitrate in Mbit/s (empty = automatic)',
        capture: 'Camera delivers {0}.',
        highHint: 'Above 1080p30 a graphics card encoder on the server is recommended (settings). Not every viewer device can play 4K or 120 fps.',
        upload: 'Needs about {0} Mbit/s upload.',
        noise: 'Noise suppression',
        echo: 'Echo cancellation and automatic gain',
        filterHint: 'Leave both off for music or audio that is already processed by OBS.',
        privacy: 'Everyone on this server with Live TV access can watch your broadcast. Recording is turned off.',
        privacyRecording: 'Everyone on this server with Live TV access can watch your broadcast. Users with recording rights may also record it; recordings stay on the server.',
        recording: '⏺ Being recorded',
        notify: 'Tell active users that I am live',
        obsHint: 'The OBS virtual camera carries no sound. Select a microphone or a virtual audio cable (for example VB-CABLE) as microphone.',
        micFailed: 'The microphone could not be opened ({0}), so there is no sound. Allow the microphone for this site in the browser and check the privacy settings of the operating system.',
        silentHint: 'No sound is arriving from the selected microphone.',
        channelsFull: 'All channels are in use. You can go live when one of these ends:',
        othersLive: 'Also live right now:',
        stopOther: 'End',
        connecting: 'Connecting…',
        connected: 'Connected',
        reconnecting: 'Connection lost, retrying…',
        preparing: 'Preparing the channel…',
        onAir: 'On air',
        duration: 'Duration: {0}',
        viewers: 'Viewers: {0}',
        liveBadge: 'LIVE – back to LiveCam',
        insecureTitle: 'The browser does not allow camera access over this address.',
        insecureText: 'Browsers allow camera access only over HTTPS or on localhost. Open Jellyfin through an https:// address (for example via a reverse proxy), or open it on the server itself as http://localhost:8096. Browsers can also be told to allow it for this address, see the README.',
        unsupported: 'This browser cannot record video. Use a current Chrome, Edge, Firefox or Safari.',
        forbidden: 'You are not allowed to broadcast.',
        errDenied: 'Access to camera or microphone was denied. Allow it in the browser’s site settings and try again.',
        errNotFound: 'No camera was found.',
        errInUse: 'The camera could not be opened. Is another program using it?',
        errDevice: 'The camera could not be opened: {0}',
        errBusy: 'All channels are in use.',
        errStart: 'The broadcast could not be started.',
        errEnded: 'The server ended the broadcast (ended by an administrator, connection lost for too long or server restarted). You can go live again.',
        errBacklog: 'The connection or the server is too slow, or the connection was down for too long. Try a lower resolution or frame rate, or a graphics card encoder.',
        errCamera: 'The camera stopped delivering video. The broadcast was ended.',
        errRecorder: 'Recording failed. The broadcast was ended.',
        errNoData: 'This browser delivered no video. The broadcast was ended. Try another microphone, resolution or browser.'
    },
    de: {
        source: 'Quelle',
        sourceCamera: 'Kamera oder Capture Card',
        sourceScreen: 'Bildschirm oder Fenster',
        shareScreen: 'Bildschirm freigeben',
        screenHint: 'Ob der Ton des Computers mitgesendet werden kann, hängt vom Browser ab: Chrome und Edge bieten das an (Haken im Dialog setzen), Firefox nicht. Das gewählte Mikrofon kommt dazu.',
        errScreen: 'Der Bildschirm ließ sich nicht freigeben: {0}',
        errScreenEnded: 'Die Bildschirmfreigabe wurde beendet. Die Sendung wurde beendet.',
        cameraOff: 'Die Kamera ist aus. Es wird nichts aufgenommen oder gesendet.',
        settings: 'Plugin-Einstellungen',
        enableCamera: 'Kamera einschalten',
        goLive: 'Live gehen',
        stop: 'Beenden',
        title: 'Titel des Streams',
        camera: 'Kamera',
        microphone: 'Mikrofon',
        noMicrophone: 'Kein Mikrofon (stumm)',
        quality: 'Auflösung',
        fps: 'Bildrate',
        bitrate: 'Videobitrate in Mbit/s (leer = automatisch)',
        capture: 'Die Kamera liefert {0}.',
        highHint: 'Oberhalb von 1080p30 wird auf dem Server ein Grafikkarten-Encoder empfohlen (Einstellungen). Nicht jedes Zuschauergerät spielt 4K oder 120 FPS ab.',
        upload: 'Braucht etwa {0} Mbit/s Upload.',
        noise: 'Rauschunterdrückung',
        echo: 'Echounterdrückung und automatische Lautstärke',
        filterHint: 'Für Musik oder bereits in OBS bearbeiteten Ton beides ausgeschaltet lassen.',
        privacy: 'Alle Nutzer dieses Servers mit Live-TV-Zugriff können deiner Sendung zusehen. Die Aufnahme ist abgeschaltet.',
        privacyRecording: 'Alle Nutzer dieses Servers mit Live-TV-Zugriff können deiner Sendung zusehen. Nutzer mit Aufnahmerecht können sie auch aufzeichnen; Aufnahmen bleiben auf dem Server.',
        recording: '⏺ Wird aufgenommen',
        notify: 'Aktiven Nutzern Bescheid geben, dass ich live bin',
        obsHint: 'Die virtuelle Kamera von OBS überträgt keinen Ton. Wähle als Mikrofon ein Mikrofon oder ein virtuelles Audiokabel (z. B. VB-CABLE).',
        micFailed: 'Das Mikrofon ließ sich nicht öffnen ({0}), deshalb gibt es keinen Ton. Erlaube das Mikrofon für diese Seite im Browser und prüfe die Datenschutzeinstellungen des Betriebssystems.',
        silentHint: 'Vom gewählten Mikrofon kommt kein Ton an.',
        channelsFull: 'Alle Sender sind belegt. Du kannst live gehen, sobald eine dieser Sendungen endet:',
        othersLive: 'Gerade ebenfalls live:',
        stopOther: 'Beenden',
        connecting: 'Verbinde…',
        connected: 'Verbunden',
        reconnecting: 'Verbindung unterbrochen, neuer Versuch…',
        preparing: 'Kanal wird vorbereitet…',
        onAir: 'Auf Sendung',
        duration: 'Dauer: {0}',
        viewers: 'Zuschauer: {0}',
        liveBadge: 'LIVE – zurück zu LiveCam',
        insecureTitle: 'Über diese Adresse ist die Kamera nicht verfügbar.',
        insecureText: 'Browser geben die Kamera nur über HTTPS oder auf localhost frei. Öffne Jellyfin über eine https://-Adresse (z. B. über einen Reverse Proxy) oder direkt auf dem Server unter http://localhost:8096.',
        unsupported: 'Dieser Browser kann kein Video aufnehmen. Nimm ein aktuelles Chrome, Edge, Firefox oder Safari.',
        forbidden: 'Du darfst nicht senden.',
        errDenied: 'Der Zugriff auf Kamera oder Mikrofon wurde verweigert. Erlaube ihn in den Website-Einstellungen des Browsers und versuche es erneut.',
        errNotFound: 'Es wurde keine Kamera gefunden.',
        errInUse: 'Die Kamera ließ sich nicht öffnen. Benutzt sie gerade ein anderes Programm?',
        errDevice: 'Die Kamera ließ sich nicht öffnen: {0}',
        errBusy: 'Alle Sender sind belegt.',
        errStart: 'Die Sendung konnte nicht gestartet werden.',
        errEnded: 'Der Server hat die Sendung beendet (von einem Administrator beendet, Verbindung zu lange unterbrochen oder Server neu gestartet). Du kannst erneut live gehen.',
        errBacklog: 'Verbindung oder Server sind zu langsam, oder die Verbindung war zu lange weg. Versuche eine niedrigere Auflösung oder Bildrate oder einen Grafikkarten-Encoder.',
        errCamera: 'Die Kamera liefert kein Bild mehr. Die Sendung wurde beendet.',
        errRecorder: 'Die Aufnahme ist fehlgeschlagen. Die Sendung wurde beendet.',
        errNoData: 'Dieser Browser hat kein Video geliefert. Die Sendung wurde beendet. Versuche ein anderes Mikrofon, eine andere Auflösung oder einen anderen Browser.'
    }
};

const QUALITIES = {
    480: { label: '480p', width: 854, height: 480, video: 1800000 },
    720: { label: '720p', width: 1280, height: 720, video: 3600000 },
    1080: { label: '1080p', width: 1920, height: 1080, video: 6000000 },
    1440: { label: '1440p', width: 2560, height: 1440, video: 12000000 },
    2160: { label: '4K (2160p)', width: 3840, height: 2160, video: 24000000 }
};
// Upload bitrate relative to 30 fps.
const FRAME_RATES = { 30: 1, 60: 1.5, 120: 2.25 };
const AUDIO_BITRATE = 128000;
const MIME_TYPES = [
    'video/webm;codecs=vp8,opus',
    'video/webm;codecs=h264,opus',
    'video/webm;codecs=vp9,opus',
    'video/webm',
    'video/mp4;codecs=avc1.42E01E,mp4a.40.2',
    'video/mp4'
];
const CHUNK_BYTES = 900 * 1024; // stays below common reverse proxy body limits
const MAX_BACKLOG_MS = 45000;
const NO_DATA_MS = 10000;
const STORE_KEY = 'livecam-settings';

function t(key, value) {
    const lang = (document.documentElement.lang || navigator.language || 'en').toLowerCase().startsWith('de') ? 'de' : 'en';
    return STRINGS[lang][key].replace('{0}', value);
}

function loadSettings() {
    try {
        return JSON.parse(localStorage.getItem(STORE_KEY)) || {};
    } catch {
        return {};
    }
}

// The microphone the user picked. Older versions also stored "none" when a microphone
// merely failed to open, so that value is not taken over from them.
function chosenMicrophone(settings) {
    return settings.mic ?? (settings.microphone === 'none' ? undefined : settings.microphone);
}

function api(path, options = {}) {
    const headers = { Authorization: `MediaBrowser Token="${ApiClient.accessToken()}"`, ...options.headers };
    return fetch(ApiClient.getUrl(path), { ...options, headers });
}

const state = {
    phase: 'off', // off | preview | starting | live
    stream: null,
    captured: [], // every track that has to be stopped to release the devices
    mixer: null,
    pacer: null, // keeps a screen that does not move delivering frames
    recorder: null,
    broadcastId: null,
    queue: [],
    sequence: 0,
    sending: false,
    retryAt: 0,
    startedAt: 0,
    connection: 'connecting',
    viewers: 0,
    onAir: false,
    remote: null, // last status answer
    message: '',
    micError: '',
    audioContext: null,
    analyser: null,
    lastSoundAt: 0,
    view: null,
    output: '',
    recording: false,
    recordingAllowed: false,
    timer: 0,
    ticks: 0,
    badge: null
};

const $ = id => state.view?.querySelector(`[data-id="${id}"]`);

function setMessage(text) {
    state.message = text;
    render();
}

function render() {
    renderBadge();
    if (!state.view) return;

    const live = state.phase === 'live' || state.phase === 'starting';
    const full = !live && !!state.remote?.full;
    $('message').textContent = state.message;
    $('message').hidden = !state.message;
    $('placeholder').hidden = !!state.stream;
    $('badge').hidden = state.phase !== 'live';
    $('enable').hidden = state.phase !== 'off';
    $('enable').textContent = t(sharesScreen() ? 'shareScreen' : 'enableCamera');
    $('cameraBox').hidden = sharesScreen();
    $('screenHint').hidden = !sharesScreen();
    $('go').hidden = !(state.phase === 'preview' || state.phase === 'starting');
    $('go').disabled = state.phase === 'starting' || full;
    $('stop').hidden = state.phase !== 'live';
    renderOthers(full);
    $('status').hidden = state.phase !== 'live';
    $('privacy').textContent = t(state.recordingAllowed ? 'privacyRecording' : 'privacy');
    $('recording').hidden = !state.recording;
    $('meterBox').hidden = !state.stream?.getAudioTracks().length;
    for (const id of ['source', 'camera', 'microphone', 'quality', 'fps', 'bitrate', 'notify', 'noise', 'echo', 'title']) {
        $(id).disabled = live;
    }

    const video = state.stream?.getVideoTracks()[0];
    const delivered = video && (sharesScreen() ? state.screenFormat : video.getSettings());
    $('capture').textContent = delivered?.width
        ? t('capture', `${delivered.width}×${delivered.height}, ${Math.round(delivered.frameRate || 0)} fps`) : '';
    $('micError').hidden = !(state.stream && state.micError);
    $('micError').textContent = t('micFailed', state.micError);
    $('obsHint').hidden = sharesScreen() || !(video && /obs/i.test(video.label));
    const audio = state.stream?.getAudioTracks()[0];
    $('silentHint').hidden = !(audio && performance.now() - state.lastSoundAt > 5000);

    if (state.phase === 'live') {
        const seconds = Math.floor((Date.now() - state.startedAt) / 1000);
        const clock = [Math.floor(seconds / 3600), Math.floor(seconds / 60) % 60, seconds % 60]
            .map(n => String(n).padStart(2, '0')).join(':');
        const connection = state.connection === 'connected' ? (state.onAir ? 'onAir' : 'preparing') : state.connection;
        $('connection').textContent = t(connection);
        $('duration').textContent = t('duration', clock);
        $('viewers').textContent = t('viewers', state.viewers);
        $('format').textContent = state.output;
    }
}

// The broadcasts of others, with a button for those the user may end.
function renderOthers(full) {
    const others = (state.remote?.broadcasts || []).filter(b => !b.id || b.id !== state.broadcastId);
    $('other').hidden = !others.length;
    $('other').classList.toggle('lc-warn', full);
    $('otherText').textContent = t(full ? 'channelsFull' : 'othersLive');

    // Rebuilt only on changes, so that a button does not vanish under the pointer.
    const key = JSON.stringify(others.map(b => [b.id, b.channel, b.canStop]));
    if ($('otherList').dataset.key === key) return;
    $('otherList').dataset.key = key;
    $('otherList').replaceChildren(...others.map(other => {
        const row = document.createElement('div');
        row.className = 'lc-other';
        const name = document.createElement('span');
        name.textContent = other.channel;
        row.append(name);
        if (other.canStop) {
            const button = Object.assign(document.createElement('button'), { type: 'button', className: 'raised emby-button', textContent: t('stopOther') });
            button.addEventListener('click', async () => {
                await api(`LiveCam/Broadcasts/${other.id}`, { method: 'DELETE' });
                await pollStatus();
            });
            row.append(button);
        }

        return row;
    }));
}

// A visible reminder on every Jellyfin page while the camera is live.
function renderBadge() {
    const wanted = state.phase === 'live' && !state.view;
    if (wanted && !state.badge) {
        const badge = document.createElement('a');
        badge.href = '#/configurationpage?name=LiveCam';
        badge.textContent = '● ' + t('liveBadge');
        badge.style.cssText = 'position:fixed;left:1em;bottom:1em;z-index:10000;background:#c62828;color:#fff;'
            + 'padding:.5em 1em;border-radius:2em;font-weight:bold;text-decoration:none';
        document.body.appendChild(badge);
        state.badge = badge;
    } else if (!wanted && state.badge) {
        state.badge.remove();
        state.badge = null;
    }
}

function fillSelect(select, options, selected) {
    select.replaceChildren(...options.map(([value, label]) => new Option(label, value)));
    if (options.some(([value]) => value === selected)) {
        select.value = selected;
    }
}

async function refreshDevices() {
    if (!state.view) return;
    const saved = loadSettings();
    const devices = await navigator.mediaDevices.enumerateDevices();
    const list = (kind, fallback) => devices.filter(d => d.kind === kind && d.deviceId)
        .map((d, i) => [d.deviceId, d.label || `${fallback} ${i + 1}`]);
    fillSelect($('camera'), list('videoinput', t('camera')), saved.camera);
    const current = state.stream && !sharesScreen()
        ? state.stream.getAudioTracks()[0]?.getSettings().deviceId ?? 'none'
        : chosenMicrophone(saved);
    fillSelect($('microphone'), [...list('audioinput', t('microphone')), ['none', t('noMicrophone')]], current);
}

// The wanted output bitrate in kbit/s, or 0 for automatic.
function customKbps() {
    const megabits = Number($('bitrate').value);
    return megabits > 0 ? Math.round(Math.min(100, Math.max(0.5, megabits)) * 1000) : 0;
}

// The upload bitrate. It is above the output bitrate, so the server's second encode loses little.
function videoBitrate() {
    const custom = customKbps();
    return custom ? custom * 1200 : Math.round(QUALITIES[$('quality').value].video * FRAME_RATES[$('fps').value]);
}

function renderUpload() {
    const megabits = Math.ceil((videoBitrate() + AUDIO_BITRATE) / 1e5 * 1.1) / 10;
    $('upload').textContent = t('upload', megabits.toLocaleString(document.documentElement.lang || undefined));
}

function saveSettings(changed) {
    const saved = loadSettings();
    const pick = id => $(id).value || saved[id];
    localStorage.setItem(STORE_KEY, JSON.stringify({
        source: $('source').value,
        camera: pick('camera'),
        mic: changed === 'microphone' ? $('microphone').value : chosenMicrophone(saved),
        quality: $('quality').value,
        fps: $('fps').value,
        bitrate: $('bitrate').value,
        notify: $('notify').checked,
        title: $('title').value,
        noise: $('noise').checked,
        echo: $('echo').checked
    }));
}

function releaseMedia() {
    state.captured.forEach(track => track.stop());
    state.captured = [];
    state.stream = null;
    state.pacer?.terminate();
    state.pacer = null;
    state.mixer?.close().catch(() => {});
    state.mixer = null;
    state.audioContext?.close().catch(() => {});
    state.audioContext = null;
    state.analyser = null;
    if (state.view) {
        $('preview').srcObject = null;
    }
    state.phase = 'off';
}

const sharesScreen = () => $('source').value === 'screen';

// Screen sound and microphone have to become one track, because a recorder takes only one.
function mixAudio(tracks) {
    state.mixer = new AudioContext();
    const output = state.mixer.createMediaStreamDestination();
    for (const track of tracks) {
        state.mixer.createMediaStreamSource(new MediaStream([track])).connect(output);
    }

    return output.stream.getAudioTracks()[0];
}

// A screen on which nothing moves delivers no frames, and without frames nothing is recorded. So the screen is
// drawn onto a canvas at a steady rate, which also keeps the size fixed when a shared window is resized.
// The clock runs in a worker, because browsers slow down page timers in background tabs.
async function pace(screenTrack, fps, limit) {
    const source = Object.assign(document.createElement('video'), { muted: true, srcObject: new MediaStream([screenTrack]) });
    await source.play().catch(() => {});
    const settings = screenTrack.getSettings();
    const width = source.videoWidth || settings.width || limit.width;
    const height = source.videoHeight || settings.height || limit.height;
    const scale = Math.min(1, limit.width / width, limit.height / height);
    const canvas = document.createElement('canvas');
    canvas.width = Math.round(width * scale / 2) * 2;
    canvas.height = Math.round(height * scale / 2) * 2;
    const context = canvas.getContext('2d', { alpha: false });
    const draw = () => {
        context.fillStyle = '#000';
        context.fillRect(0, 0, canvas.width, canvas.height);
        if (source.videoWidth) {
            const fit = Math.min(canvas.width / source.videoWidth, canvas.height / source.videoHeight);
            const w = source.videoWidth * fit;
            const h = source.videoHeight * fit;
            context.drawImage(source, (canvas.width - w) / 2, (canvas.height - h) / 2, w, h);
        }
    };
    draw();
    const track = canvas.captureStream().getVideoTracks()[0];
    const url = URL.createObjectURL(new Blob([`setInterval(() => postMessage(0), ${1000 / fps})`], { type: 'text/javascript' }));
    state.pacer = new Worker(url);
    URL.revokeObjectURL(url);
    state.pacer.onmessage = draw;
    state.screenFormat = { width: canvas.width, height: canvas.height, frameRate: fps };
    return track;
}

// The screen (and its sound, where the browser offers it) plus the chosen microphone.
async function openScreen(video, audio, fps, limit) {
    // Must be the first request: browsers show the dialog only right after a click.
    const screen = await navigator.mediaDevices.getDisplayMedia({ video, audio: true });
    state.captured.push(...screen.getTracks());
    const sound = [...screen.getAudioTracks()];
    if (audio) {
        try {
            const microphone = await navigator.mediaDevices.getUserMedia({ audio });
            state.captured.push(...microphone.getTracks());
            sound.push(...microphone.getAudioTracks());
        } catch (error) {
            state.micError = error.name;
        }
    }

    const track = sound.length > 1 ? mixAudio(sound) : sound[0];
    const picture = await pace(screen.getVideoTracks()[0], fps, limit);
    state.captured.push(picture);
    return new MediaStream([picture, ...(track ? [track] : [])]);
}

async function openCamera(video, audio) {
    try {
        return await navigator.mediaDevices.getUserMedia({ video, audio });
    } catch (error) {
        if (!audio) throw error;
        // No usable microphone: continue without sound rather than not at all, but say so.
        state.micError = error.name;
        return navigator.mediaDevices.getUserMedia({ video, audio: false });
    }
}

async function openMedia() {
    const settings = loadSettings();
    const quality = QUALITIES[$('quality').value];
    const video = {
        width: { ideal: quality.width },
        height: { ideal: quality.height },
        frameRate: { ideal: Number($('fps').value) },
        ...(settings.camera && { deviceId: { ideal: settings.camera } })
    };
    const microphone = chosenMicrophone(settings);
    const audio = microphone === 'none' ? false : {
        noiseSuppression: $('noise').checked,
        echoCancellation: $('echo').checked,
        autoGainControl: $('echo').checked,
        ...(microphone && { deviceId: { ideal: microphone } })
    };

    releaseMedia();
    state.micError = '';
    const screen = sharesScreen();
    let stream;
    if (screen) {
        const { deviceId, ...size } = video;
        stream = await openScreen(size, audio, Number($('fps').value), quality);
    } else {
        stream = await openCamera(video, audio);
        state.captured.push(...stream.getTracks());
    }

    // The user may have left the page while the browser was asking for permission.
    if (!state.view) {
        releaseMedia();
        return;
    }

    state.stream = stream;
    state.phase = 'preview';
    $('preview').srcObject = stream;
    // For a screen the first captured track is the screen itself; it ends when sharing is stopped in the browser.
    (screen ? state.captured[0] : stream.getVideoTracks()[0]).addEventListener('ended', () => {
        if (state.phase === 'live') {
            end(t(screen ? 'errScreenEnded' : 'errCamera'));
        } else {
            releaseMedia();
            render();
        }
    });
    startMeter(stream);
    await refreshDevices();
}

async function enableCamera() {
    setMessage('');
    try {
        await openMedia();
    } catch (error) {
        const key = { NotAllowedError: 'errDenied', NotFoundError: 'errNotFound', NotReadableError: 'errInUse' }[error.name];
        if (sharesScreen()) {
            releaseMedia();
            // Closing the browser's dialog is not an error.
            setMessage(error.name === 'NotAllowedError' ? '' : t('errScreen', error.name));
        } else {
            setMessage(key ? t(key) : t('errDevice', error.name));
        }
    }
    render();
}

function startMeter(stream) {
    if (!stream.getAudioTracks().length) return;
    state.audioContext = new AudioContext();
    state.analyser = state.audioContext.createAnalyser();
    state.analyser.fftSize = 1024;
    state.audioContext.createMediaStreamSource(stream).connect(state.analyser);
    state.lastSoundAt = performance.now();

    const samples = new Float32Array(state.analyser.fftSize);
    const analyser = state.analyser;
    const draw = () => {
        if (state.analyser !== analyser) return;
        analyser.getFloatTimeDomainData(samples);
        const peak = samples.reduce((max, s) => Math.max(max, Math.abs(s)), 0);
        if (peak > 0.002) state.lastSoundAt = performance.now();
        if (state.view) {
            const decibel = 20 * Math.log10(peak || 1e-6);
            $('meter').style.width = `${Math.max(0, Math.min(100, (decibel + 60) / 60 * 100))}%`;
        }
        setTimeout(draw, 100);
    };
    draw();
}

async function goLive() {
    if (state.phase !== 'preview') return;
    setMessage('');
    saveSettings();
    state.phase = 'starting';
    render();

    const video = sharesScreen() ? state.screenFormat : state.stream.getVideoTracks()[0].getSettings();
    const quality = QUALITIES[$('quality').value];
    const fps = Math.min(Number($('fps').value), Math.round(video.frameRate || 30));
    // Large pictures need the browser's H.264 encoder, which is usually hardware accelerated.
    const large = Number($('quality').value) * fps > 1080 * 30;
    const preferred = large ? [...MIME_TYPES].sort((a, b) => b.includes('h264') - a.includes('h264')) : MIME_TYPES;
    // Firefox records nothing at all if an audio codec is named but there is no audio track.
    const hasAudio = state.stream.getAudioTracks().length > 0;
    const types = hasAudio ? preferred : preferred.map(type => type.replace(/,(opus|mp4a[\d.]*)$/, ''));
    const mimeType = types.find(type => MediaRecorder.isTypeSupported(type)) || '';
    try {
        const recorder = new MediaRecorder(state.stream, {
            mimeType,
            videoBitsPerSecond: videoBitrate(),
            audioBitsPerSecond: AUDIO_BITRATE,
            videoKeyFrameIntervalDuration: 2000
        });
        const response = await api('LiveCam/Broadcasts', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                Title: $('title').value,
                Quality: Number($('quality').value),
                Fps: fps,
                BitrateKbps: customKbps(),
                Notify: $('notify').checked,
                Language: document.documentElement.lang || navigator.language,
                MimeType: recorder.mimeType || mimeType,
                HasAudio: hasAudio,
                Width: video.width || quality.width,
                Height: video.height || quality.height
            })
        });
        if (!response.ok) {
            throw new Error(response.status === 409 ? 'errBusy' : response.status === 403 ? 'forbidden' : 'errStart');
        }

        const { Id, Width, Height, Fps, Encoder, BitrateKbps } = await response.json();
        state.output = `${Width}×${Height}, ${Fps} fps, ${Encoder === 'software' ? 'CPU' : Encoder.toUpperCase()}, ${(BitrateKbps / 1000).toLocaleString(document.documentElement.lang || undefined)} Mbit/s`;
        Object.assign(state, {
            broadcastId: Id, recorder, queue: [], sequence: 0, retryAt: 0, phase: 'live',
            startedAt: Date.now(), connection: 'connecting', viewers: 0, onAir: false
        });
        let delivered = false;
        setTimeout(() => {
            if (!delivered && state.recorder === recorder) end(t('errNoData'));
        }, NO_DATA_MS);
        recorder.ondataavailable = event => {
            if (state.recorder !== recorder) return;
            delivered ||= event.data.size > 0;
            for (let at = 0; at < event.data.size; at += CHUNK_BYTES) {
                state.queue.push({ data: event.data.slice(at, at + CHUNK_BYTES), at: performance.now() });
            }
            pump();
        };
        recorder.onerror = () => end(t('errRecorder'));
        recorder.start(500);
    } catch (error) {
        state.phase = 'preview';
        state.message = t(STRINGS.en[error.message] ? error.message : 'errStart');
    }
    render();
}

// Sends the queued chunks in order. It is driven by the recorder, not by timers, because
// browsers throttle timers in background tabs.
async function pump() {
    if (state.sending || state.phase !== 'live') return;
    if (state.queue.length && performance.now() - state.queue[0].at > MAX_BACKLOG_MS) {
        end(t('errBacklog'));
        return;
    }
    if (performance.now() < state.retryAt) return;

    state.sending = true;
    const id = state.broadcastId;
    try {
        while (state.queue.length && state.broadcastId === id) {
            const response = await api(`LiveCam/Broadcasts/${id}/Chunks/${state.sequence}`, {
                method: 'POST',
                headers: { 'Content-Type': 'application/octet-stream' },
                body: state.queue[0].data,
                signal: AbortSignal.timeout(10000)
            });
            if (state.broadcastId !== id) break;
            if (response.status === 204) {
                state.queue.shift();
                state.sequence++;
                state.connection = 'connected';
            } else if ([401, 403, 404, 409].includes(response.status)) {
                end(t('errEnded'));
            } else {
                throw new Error(`HTTP ${response.status}`);
            }
        }
    } catch {
        if (state.broadcastId === id) {
            state.connection = 'reconnecting';
            state.retryAt = performance.now() + 1000;
        }
    } finally {
        state.sending = false;
    }
    render();
}

// Ends the broadcast and releases camera and microphone.
async function end(message = '') {
    const id = state.broadcastId;
    const recorder = state.recorder;
    state.broadcastId = null;
    state.recorder = null;
    state.queue = [];
    if (recorder && recorder.state !== 'inactive') {
        recorder.stop();
    }
    releaseMedia();
    state.message = message;
    render();
    if (id) {
        try {
            await api(`LiveCam/Broadcasts/${id}`, { method: 'DELETE', signal: AbortSignal.timeout(20000) });
        } catch {
            // Unreachable server: its timeout ends the broadcast.
        }
        await pollStatus();
    }
}

async function pollStatus() {
    try {
        const response = await api(`LiveCam/Status${state.broadcastId ? `?id=${state.broadcastId}` : ''}`, { signal: AbortSignal.timeout(8000) });
        if (response.status === 403) {
            if (state.view) {
                $('blocked').textContent = t('forbidden');
                $('blocked').hidden = false;
                $('app').hidden = true;
            }
            return;
        }
        if (!response.ok) return;
        const status = await response.json();
        state.remote = {
            full: status.Full,
            broadcasts: status.Broadcasts.map(b => ({ id: b.Id, channel: b.Channel, canStop: b.CanStop })),
            maxQuality: status.MaxQuality,
            maxFps: status.MaxFps
        };
        state.viewers = status.Viewers;
        state.recording = status.Recording;
        state.recordingAllowed = status.RecordingAllowed;
        state.onAir = status.OnAir;
        renderQualities();
    } catch {
        // Temporary; the next poll tries again.
    }
    render();
}

// Offers the choices up to the configured maximum, keeping the current one if possible.
function fillLimited(id, entries, max, fallback) {
    const select = $(id);
    const current = select.value || loadSettings()[id] || fallback;
    const options = entries.filter(([value]) => Number(value) <= max);
    if (select.options.length !== options.length) {
        fillSelect(select, options, current);
        if (!options.some(([value]) => value === current)) {
            select.value = options[options.length - 1][0];
        }
    }
}

function renderQualities() {
    if (!state.view || state.phase === 'live') return;
    fillLimited('quality', Object.entries(QUALITIES).map(([h, q]) => [h, q.label]), state.remote?.maxQuality || 2160, '720');
    fillLimited('fps', Object.keys(FRAME_RATES).map(f => [f, `${f} fps`]), state.remote?.maxFps || 120, '30');
    renderUpload();
}

function tick() {
    render();
    if (++state.ticks % 5 === 0 && (state.view || state.phase === 'live')) {
        pollStatus();
    }
    if (!state.view && state.phase !== 'live') {
        clearInterval(state.timer);
        state.timer = 0;
    }
}

window.addEventListener('beforeunload', event => {
    if (state.phase === 'live') {
        event.preventDefault();
        event.returnValue = '';
    }
});
window.addEventListener('pagehide', () => {
    if (state.broadcastId) {
        api(`LiveCam/Broadcasts/${state.broadcastId}`, { method: 'DELETE', keepalive: true });
    }
});

export default function (view) {
    view.addEventListener('viewshow', async () => {
        state.view = view;
        view.querySelectorAll('[data-t]').forEach(el => { el.textContent = t(el.dataset.t); });
        view.querySelectorAll('[data-t-label]').forEach(el => {
            if (el.setLabel) {
                el.setLabel(t(el.dataset.tLabel));
            } else if (!el.labels.length) {
                // Outside the Jellyfin web client, selects have no built-in label.
                el.id = `lc-${el.dataset.id}`;
                el.before(Object.assign(document.createElement('label'), { htmlFor: el.id, textContent: t(el.dataset.tLabel) }));
            }
        });
        $('settings').hidden = !!view.closest('#lc-root');
        // The browser decides where a page may use the camera; its settings can allow it for http addresses too.
        const insecure = !navigator.mediaDevices?.getUserMedia;
        const unsupported = !insecure && !window.MediaRecorder;
        if (insecure || unsupported) {
            $('blocked').textContent = insecure ? `${t('insecureTitle')} ${t('insecureText')}` : t('unsupported');
            $('blocked').hidden = false;
            $('app').hidden = true;
            return;
        }

        const saved = loadSettings();
        // Phones cannot share their screen from a web page.
        const canShare = !!navigator.mediaDevices.getDisplayMedia;
        $('sourceBox').hidden = !canShare;
        if (!state.stream) {
            fillSelect($('source'), [['camera', t('sourceCamera')], ...(canShare ? [['screen', t('sourceScreen')]] : [])], saved.source);
        }
        $('title').value = saved.title || '';
        $('bitrate').value = saved.bitrate || '';
        $('notify').checked = !!saved.notify;
        $('noise').checked = !!saved.noise;
        $('echo').checked = !!saved.echo;
        renderQualities();
        if (state.stream) {
            $('preview').srcObject = state.stream;
        }
        await refreshDevices();
        if (!state.timer) {
            state.timer = setInterval(tick, 1000);
        }
        await pollStatus();
    });

    view.addEventListener('viewhide', () => {
        state.view = null;
        // Without a broadcast there is no reason to keep the camera open.
        if (state.phase !== 'live' && state.phase !== 'starting') {
            releaseMedia();
            state.message = '';
        }
        renderBadge();
    });

    const on = (id, type, handler) => view.querySelector(`[data-id="${id}"]`).addEventListener(type, handler);
    on('enable', 'click', enableCamera);
    on('go', 'click', goLive);
    on('stop', 'click', () => end());
    for (const id of ['camera', 'microphone', 'quality', 'fps', 'noise', 'echo']) {
        on(id, 'change', () => {
            saveSettings(id);
            renderUpload();
            if (state.phase === 'preview') enableCamera();
        });
    }
    on('source', 'change', () => {
        saveSettings();
        setMessage('');
        const wasOpen = state.phase === 'preview';
        releaseMedia();
        render();
        // Choosing the source is a click too, so an open preview switches right away.
        if (wasOpen) enableCamera();
    });
    on('title', 'change', () => saveSettings());
    on('notify', 'change', () => saveSettings());
    on('bitrate', 'input', renderUpload);
    on('bitrate', 'change', () => saveSettings());
}
