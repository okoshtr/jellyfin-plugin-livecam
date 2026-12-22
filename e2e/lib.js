// Shared helpers for the browser tests.
const { chromium } = require('playwright');

const URL_BASE = process.env.JF_URL || 'http://localhost:8096';
const AUTH = 'MediaBrowser Client="e2e", Device="e2e", DeviceId="e2e", Version="1"';

async function token(user = 'admin', base = URL_BASE) {
    const response = await fetch(`${base}/Users/AuthenticateByName`, {
        method: 'POST',
        headers: { Authorization: AUTH, 'Content-Type': 'application/json' },
        body: JSON.stringify({ Username: user, Pw: `test-${user}-pw` })
    });
    if (!response.ok) throw new Error(`login ${user}: ${response.status}`);
    return (await response.json()).AccessToken;
}

async function call(path, userToken, options = {}, base = URL_BASE) {
    const headers = { Authorization: userToken ? `${AUTH}, Token="${userToken}"` : AUTH, ...options.headers };
    return fetch(base + path, { ...options, headers });
}

function launch(args = []) {
    return chromium.launch({
        args: ['--use-fake-device-for-media-stream', '--use-fake-ui-for-media-stream',
            '--autoplay-policy=no-user-gesture-required', ...args]
    });
}

// Replaces the camera with a canvas that shows the wall clock as a barcode (48 bit milliseconds)
// and flashes white for 100 ms at every full second, together with a beep.
async function installClockCamera(context, { audio = true } = {}) {
    await context.addInitScript(withAudio => {
        const real = navigator.mediaDevices?.getUserMedia?.bind(navigator.mediaDevices);
        if (!real) return;
        navigator.mediaDevices.getUserMedia = async constraints => {
            const canvas = document.createElement('canvas');
            // Honour the requested size and frame rate, like a camera would; drawing is in 1280x720 units.
            canvas.width = constraints.video?.width?.ideal || 1280;
            canvas.height = constraints.video?.height?.ideal || 720;
            const fps = constraints.video?.frameRate?.ideal || 30;
            const g = canvas.getContext('2d');
            g.scale(canvas.width / 1280, canvas.height / 720);
            // Timers of hidden tabs are throttled, timers in a worker are not. A real camera is not affected either way.
            const every = (ms, work) => {
                const worker = new Worker(URL.createObjectURL(new Blob([`setInterval(() => postMessage(0), ${ms})`])));
                worker.onmessage = work;
            };
            const draw = () => {
                const now = Date.now();
                g.fillStyle = '#204060';
                g.fillRect(0, 0, 1280, 720);
                for (let bit = 0; bit < 48; bit++) {
                    g.fillStyle = Math.floor(now / 2 ** bit) % 2 ? '#fff' : '#000';
                    g.fillRect(bit * 26 + 16, 40, 26, 120);
                }
                g.fillStyle = now % 1000 < 100 ? '#fff' : '#000';
                g.fillRect(440, 300, 400, 300);
                g.fillStyle = '#fff';
                g.font = '60px monospace';
                g.fillText(new Date(now).toISOString().slice(11, 23), 40, 260);
            };
            every(1000 / Math.max(60, fps), draw);
            const stream = canvas.captureStream(fps);
            if (withAudio && constraints.audio) {
                const ac = new AudioContext();
                const out = ac.createMediaStreamDestination();
                const osc = ac.createOscillator();
                const gain = ac.createGain();
                gain.gain.value = 0;
                osc.frequency.value = 1000;
                osc.connect(gain).connect(out);
                osc.start();
                let scheduled = 0;
                every(50, () => {
                    const next = Math.ceil((Date.now() + 1) / 1000) * 1000;
                    if (next === scheduled || next - Date.now() > 300) return;
                    scheduled = next;
                    const at = ac.currentTime + (next - Date.now()) / 1000;
                    gain.gain.setValueAtTime(0.8, at);
                    gain.gain.setValueAtTime(0, at + 0.1);
                });
                stream.addTrack(out.stream.getAudioTracks()[0]);
            }
            return stream;
        };
    }, audio);
}

async function login(page, user, base = URL_BASE) {
    await page.goto(`${base}/web/#/login`);
    const manual = page.locator('.btnManual');
    const name = page.locator('#txtManualName');
    await manual.or(name).first().waitFor();
    if (await manual.isVisible()) await manual.click();
    await name.fill(user);
    await page.locator('#txtManualPassword').fill(`test-${user}-pw`);
    await page.locator('#txtManualPassword').press('Enter');
    await page.waitForURL(/#\/home/);
}

async function openLiveCam(page, base = URL_BASE) {
    await page.goto(`${base}/web/#/configurationpage?name=LiveCam`);
    await page.locator('#liveCamPage [data-id="enable"]:visible, #liveCamPage [data-id="blocked"]:visible, #liveCamPage [data-id="stop"]:visible').first().waitFor();
}

async function goLive(page, base = URL_BASE) {
    await openLiveCam(page, base);
    await page.click('#liveCamPage [data-id="enable"]');
    await page.click('#liveCamPage [data-id="go"]');
    await page.locator('#liveCamPage [data-id="stop"]').waitFor();
}

async function findChannel(userToken, base = URL_BASE) {
    const response = await call('/LiveTv/Channels', userToken, {}, base);
    const channels = (await response.json()).Items || [];
    return channels.find(c => c.Name === 'LiveCam');
}

async function waitForChannel(userToken, base = URL_BASE, timeout = 20000) {
    const end = Date.now() + timeout;
    while (Date.now() < end) {
        const channel = await findChannel(userToken, base);
        if (channel) return channel;
        await new Promise(r => setTimeout(r, 250));
    }
    throw new Error('channel did not appear');
}

async function play(page, channel, base = URL_BASE) {
    await page.goto(`${base}/web/#/details?id=${channel.Id}&serverId=${channel.ServerId}`);
    await page.locator('.btnPlay:visible').first().click();
}

// Reads the barcode from the playing video: how old is the picture on screen?
function sampleLatency(page) {
    return page.evaluate(() => {
        const video = [...document.querySelectorAll('video')].find(v => v.videoWidth);
        if (!video || video.paused) return null;
        const canvas = document.createElement('canvas');
        canvas.width = 1280;
        canvas.height = 720;
        const g = canvas.getContext('2d', { willReadFrequently: true });
        g.drawImage(video, 0, 0, 1280, 720);
        let value = 0;
        for (let bit = 0; bit < 48; bit++) {
            if (g.getImageData(bit * 26 + 29, 100, 1, 1).data[0] > 128) value += 2 ** bit;
        }
        const age = Date.now() - value;
        return age > -1000 && age < 600000 ? age / 1000 : null;
    });
}

async function waitForPicture(page, timeout = 40000) {
    const start = Date.now();
    while (Date.now() - start < timeout) {
        const latency = await sampleLatency(page);
        if (latency !== null) return { seconds: (Date.now() - start) / 1000, latency };
        await page.waitForTimeout(200);
    }
    throw new Error('no picture');
}

// Measures sound and picture on the viewer side: offset between the flash and the beep of each second.
function sampleSync(page, seconds) {
    return page.evaluate(async duration => {
        const video = [...document.querySelectorAll('video')].find(v => v.videoWidth);
        if (!window.lcAudio) {
            const context = new AudioContext();
            const analyser = context.createAnalyser();
            analyser.fftSize = 256;
            const source = context.createMediaElementSource(video);
            source.connect(analyser);
            source.connect(context.destination);
            await context.resume();
            window.lcAudio = analyser;
        }
        const analyser = window.lcAudio;
        const samples = new Float32Array(analyser.fftSize);
        const canvas = document.createElement('canvas');
        canvas.width = 64;
        canvas.height = 36;
        const g = canvas.getContext('2d', { willReadFrequently: true });
        const flashes = [];
        const beeps = [];
        let white = true;
        let loud = 0;
        let maxPeak = 0;
        let running = true;
        const frame = now => {
            g.drawImage(video, 0, 0, 64, 36);
            const isWhite = g.getImageData(32, 22, 1, 1).data[0] > 160;
            if (isWhite && !white) flashes.push(now);
            white = isWhite;
            if (running) video.requestVideoFrameCallback(frame);
        };
        video.requestVideoFrameCallback(frame);
        const timer = setInterval(() => {
            analyser.getFloatTimeDomainData(samples);
            const peak = samples.reduce((m, s) => Math.max(m, Math.abs(s)), 0);
            maxPeak = Math.max(maxPeak, peak);
            const now = performance.now();
            if (peak > 0.1) {
                if (now - loud > 500) beeps.push(now);
                loud = now;
            }
        }, 4);
        await new Promise(r => setTimeout(r, duration * 1000));
        running = false;
        clearInterval(timer);
        const offsets = flashes
            .map(f => beeps.reduce((best, b) => Math.abs(b - f) < Math.abs(best) ? b - f : best, 1e9))
            .filter(o => Math.abs(o) < 500)
            .sort((a, b) => a - b);
        return {
            flashes: flashes.length, beeps: beeps.length, peak: Math.round(maxPeak * 100) / 100,
            medianOffsetMs: offsets.length ? Math.round(offsets[Math.floor(offsets.length / 2)]) : null
        };
    }, seconds);
}

async function stopBroadcast(page) {
    await page.click('#liveCamPage [data-id="stop"]');
    await page.locator('#liveCamPage [data-id="enable"]:visible').waitFor();
}

async function waitUntil(check, timeout = 30000, what = 'condition') {
    const end = Date.now() + timeout;
    while (Date.now() < end) {
        if (await check()) return;
        await new Promise(r => setTimeout(r, 250));
    }
    throw new Error(`timeout waiting for ${what}`);
}

module.exports = { sampleSync, stopBroadcast, waitUntil, URL_BASE, token, call, launch, installClockCamera, login, openLiveCam, goLive, findChannel, waitForChannel, play, sampleLatency, waitForPicture };
