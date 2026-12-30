// Long run: the broadcaster sits in a background tab, one viewer watches the whole time.
// Once a minute latency, sync, memory, CPU and disk use are logged.
// Usage: xvfb-run -a node soak.js [minutes]
const assert = require('node:assert');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { execFileSync, spawn } = require('node:child_process');
const { chromium } = require('playwright');
const lib = require('./lib');

const CONTAINER = process.env.JF_CONTAINER || 'livecam-jf';
const minutes = Number(process.argv[2] || 60);
const sh = cmd => execFileSync('docker', ['exec', CONTAINER, 'sh', '-c', cmd], { encoding: 'utf8' }).trim();
const ingest = () => sh('for p in /proc/[0-9]*; do if grep -q "pipe:0" $p/cmdline 2>/dev/null && grep -q ffmpeg $p/comm 2>/dev/null; then echo $(awk \'{print $14+$15}\' $p/stat) $(awk \'/VmRSS/{print $2}\' $p/status); fi; done')
    .split(' ').map(Number);
const jellyfinRss = () => Number(sh('for p in /proc/[0-9]*; do if grep -qx jellyfin $p/comm 2>/dev/null; then awk \'/VmRSS/{print $2}\' $p/status; fi; done | head -1'));
const diskKb = dir => Number(sh(`du -sk ${dir} 2>/dev/null | cut -f1`));

const CDP = 'http://127.0.0.1:9333';
const sleep = ms => new Promise(r => setTimeout(r, ms));

// Plain DevTools protocol: Playwright would emulate a focused, visible page while it is attached.
async function visibilityOfBroadcastTab() {
    const tab = (await (await fetch(`${CDP}/json/list`)).json()).find(t => t.url.includes('LiveCam'));
    const ws = new WebSocket(tab.webSocketDebuggerUrl);
    await new Promise(r => { ws.onopen = r; });
    const answer = new Promise(r => { ws.onmessage = e => r(JSON.parse(e.data).result.result.value); });
    ws.send(JSON.stringify({ id: 1, method: 'Runtime.evaluate', params: { expression: 'document.visibilityState' } }));
    const state = await answer;
    ws.close();
    return state;
}

(async () => {
    const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'livecam-chrome-'));
    const chrome = spawn('google-chrome', ['--no-sandbox', '--no-first-run', '--remote-debugging-port=9333', `--user-data-dir=${profile}`,
        '--use-fake-ui-for-media-stream', '--use-fake-device-for-media-stream', '--autoplay-policy=no-user-gesture-required', 'about:blank'], { stdio: 'ignore' });
    process.on('exit', () => chrome.kill('SIGKILL'));
    await lib.waitUntil(() => fetch(`${CDP}/json/version`).then(() => true, () => false), 20000, 'chrome');

    let attached = await chromium.connectOverCDP(CDP);
    const senderContext = attached.contexts()[0];
    await lib.installClockCamera(senderContext);
    const sender = await senderContext.newPage();
    await lib.login(sender, 'admin');
    await lib.goLive(sender);
    await attached.close(); // detaches only

    await fetch(`${CDP}/json/new?about:blank`, { method: 'PUT' });
    await sleep(2000);
    const visibility = await visibilityOfBroadcastTab();
    console.log('broadcaster tab is', visibility);
    assert.strictEqual(visibility, 'hidden');

    const viewerBrowser = await lib.launch();
    const viewer = await (await viewerBrowser.newContext()).newPage();
    await lib.login(viewer, 'viewer');
    const token = await lib.token('viewer');
    await lib.play(viewer, await lib.waitForChannel(token));
    await lib.waitForPicture(viewer);

    console.log('min | latency s | sync ms | ingest cpu % | ingest MB | jellyfin MB | transcodes MB | config MB | stalls');
    let ticks = ingest()[0];
    let last = Date.now();
    let problems = 0;
    for (let minute = 1; minute <= minutes; minute++) {
        await viewer.waitForTimeout(Math.max(0, last + 60000 - Date.now() - 6000));
        const sync = await lib.sampleSync(viewer, 6);
        const latency = await lib.sampleLatency(viewer);
        const [now, rss] = ingest();
        const elapsed = (Date.now() - last) / 1000;
        last = Date.now();
        const stalls = await viewer.evaluate(() => {
            const video = document.querySelector('video');
            return video ? (video.paused ? 'paused' : video.readyState < 3 ? 'buffering' : '-') : 'no video';
        });
        console.log([minute, latency?.toFixed(1), sync.medianOffsetMs, ((now - ticks) / elapsed).toFixed(0), (rss / 1024).toFixed(0),
            (jellyfinRss() / 1024).toFixed(0), (diskKb('/cache/transcodes') / 1024).toFixed(0), (diskKb('/config') / 1024).toFixed(0), stalls].join(' | '));
        ticks = now;
        if (latency === null || latency > 20) problems++;
    }
    const status = await (await lib.call('/LiveCam/Status', await lib.token())).json();
    assert(status.Broadcasts.length === 1, 'still broadcasting');
    console.log('broadcaster tab at the end is', await visibilityOfBroadcastTab());
    attached = await chromium.connectOverCDP(CDP);
    const tab = attached.contexts()[0].pages().find(p => p.url().includes('LiveCam'));
    await tab.bringToFront();
    await lib.stopBroadcast(tab);
    await lib.waitUntil(async () => !await lib.findChannel(token), 30000, 'removal');
    assert.strictEqual(problems, 0, `${problems} minutes without a current picture`);
    console.log(`PASS soak ${minutes} min`);
    await viewerBrowser.close();
    chrome.kill();
    process.exit(0);
})().catch(e => { console.error('FAIL', e.message); process.exit(1); });
