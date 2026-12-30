// The mandatory test cases against a fresh Jellyfin (see setup.sh).
// Usage: node tests.js [case ...]   Results are printed as PASS/FAIL lines.
const assert = require('node:assert');
const { execFileSync } = require('node:child_process');
const { chromium } = require('playwright');
const lib = require('./lib');

const CONTAINER = process.env.JF_CONTAINER || 'livecam-jf';
const PLUGIN_ID = '7b0c7a52-3a1f-4f0a-9d2e-5c6b1a9e4d31';
const docker = (...args) => execFileSync('docker', args, { encoding: 'utf8' });
const sleep = ms => new Promise(r => setTimeout(r, ms));
const ingestProcesses = () => docker('top', CONTAINER, '-eo', 'pid,args').split('\n').filter(l => l.includes('pipe:0')).length;
const info = (...args) => console.log('     ', ...args);

async function newPage(browser, user, { camera, ...options } = {}) {
    const context = await browser.newContext(options);
    if (camera) await lib.installClockCamera(context, camera);
    const page = await context.newPage();
    await lib.login(page, user);
    return page;
}

// The startup screen already answers some requests, so wait for a successful sign-in.
const serverReady = () => lib.waitUntil(() => lib.token('viewer').then(() => true, () => false), 90000, 'server');

const gone = async token => !await lib.findChannel(token);

async function mediaStreams(token, channel) {
    const response = await lib.call(`/Items/${channel.Id}/PlaybackInfo`, token, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ AutoOpenLiveStream: true, UserId: (await (await lib.call('/Users/Me', token)).json()).Id })
    });
    const data = await response.json();
    const source = data.MediaSources[0];
    await lib.call(`/LiveStreams/Close?liveStreamId=${source.LiveStreamId}`, token, { method: 'POST' });
    return source.MediaStreams;
}

const cases = {
    async watch(browser) {
        const sender = await newPage(browser, 'admin', { camera: {} });
        const viewer = await newPage(browser, 'viewer');
        const token = await lib.token('viewer');
        await lib.goLive(sender);
        const channel = await lib.waitForChannel(token);
        await lib.play(viewer, channel);
        const picture = await lib.waitForPicture(viewer, 15000);
        await viewer.waitForTimeout(3000);
        const sync = await lib.sampleSync(viewer, 8);
        info(`picture ${picture.seconds.toFixed(1)} s after play, latency ${(await lib.sampleLatency(viewer)).toFixed(1)} s, sync`, JSON.stringify(sync));
        assert(sync.beeps >= 6, 'sound');
        assert(Math.abs(sync.medianOffsetMs) < 200, 'sync');
        const programme = (await (await lib.call(`/LiveTv/Programs?channelIds=${channel.Id}`, token)).json()).Items;
        assert.strictEqual(programme.length, 1);
        await lib.stopBroadcast(sender);
        await lib.waitUntil(() => gone(token), 30000, 'channel removal');
        assert.strictEqual(ingestProcesses(), 0);
    },

    async threeViewers(browser) {
        const sender = await newPage(browser, 'admin', { camera: {} });
        const viewers = await Promise.all(['viewer', 'viewer2', 'viewer3'].map(u => newPage(browser, u)));
        const token = await lib.token('viewer');
        await lib.goLive(sender);
        const channel = await lib.waitForChannel(token);
        for (const viewer of viewers.slice(0, 2)) {
            await lib.play(viewer, channel);
            await lib.waitForPicture(viewer, 20000);
        }
        await sleep(25000);
        await lib.play(viewers[2], channel);
        await lib.waitForPicture(viewers[2], 20000);
        await sleep(5000);
        const latencies = await Promise.all(viewers.map(lib.sampleLatency));
        info('latency per viewer (third joined 25 s later):', latencies.map(l => l?.toFixed(1)).join(' / '));
        assert(latencies.every(l => l !== null && l < 15), 'all see a current picture');
        assert.strictEqual(ingestProcesses(), 1);
        const viewersShown = (await sender.textContent('#liveCamPage [data-id="viewers"]')).replace(/\D/g, '');
        info('viewer count shown to broadcaster:', viewersShown);
        assert.strictEqual(viewersShown, '3');
        await lib.stopBroadcast(sender);
        await lib.waitUntil(() => gone(token), 30000, 'channel removal');
    },

    async noMicrophone(browser) {
        const sender = await newPage(browser, 'admin', { camera: { audio: false } });
        const viewer = await newPage(browser, 'viewer');
        const token = await lib.token('viewer');
        await lib.goLive(sender);
        const channel = await lib.waitForChannel(token);
        const streams = await mediaStreams(token, channel);
        assert(streams.some(s => s.Type === 'Audio' && s.Codec === 'aac'), 'silent audio track');
        await lib.play(viewer, channel);
        await lib.waitForPicture(viewer);
        await viewer.waitForTimeout(8000);
        const latency = await lib.sampleLatency(viewer);
        const sync = await lib.sampleSync(viewer, 5);
        info(`latency ${latency?.toFixed(1)} s, peak level ${sync.peak}`);
        assert(latency !== null && latency < 15);
        assert.strictEqual(sync.beeps, 0);
        await lib.stopBroadcast(sender);
        await lib.waitUntil(() => gone(token), 30000, 'channel removal');
    },

    async outage(browser) {
        const sender = await newPage(browser, 'admin', { camera: {} });
        const viewer = await newPage(browser, 'viewer');
        const token = await lib.token('viewer');
        await lib.goLive(sender);
        const channel = await lib.waitForChannel(token);
        await lib.play(viewer, channel);
        await lib.waitForPicture(viewer);
        await sleep(5000);
        const before = await lib.sampleLatency(viewer);
        await sender.context().setOffline(true);
        await sleep(10000);
        await sender.context().setOffline(false);
        await sleep(20000);
        const after = await lib.sampleLatency(viewer);
        const status = await (await lib.call('/LiveCam/Status', await lib.token())).json();
        const connection = await sender.textContent('#liveCamPage [data-id="connection"]');
        info(`latency before ${before?.toFixed(1)} s, 20 s after the outage ${after?.toFixed(1)} s, sender shows "${connection}"`);
        assert(status.Broadcasts.length === 1);
        assert(after !== null && after < 30, 'viewer has a recent picture again');
        await lib.stopBroadcast(sender);
        await lib.waitUntil(() => gone(token), 30000, 'channel removal');
    },

    async hardClose() {
        const server = await chromium.launchServer({ args: ['--use-fake-device-for-media-stream', '--use-fake-ui-for-media-stream'] });
        const remote = await chromium.connect(server.wsEndpoint());
        const sender = await newPage(remote, 'admin');
        const token = await lib.token('viewer');
        await lib.goLive(sender); // Chrome's own fake camera
        await lib.waitForChannel(token);
        const killed = Date.now();
        server.process().kill('SIGKILL');
        await lib.waitUntil(async () => ingestProcesses() === 0 && await gone(token), 60000, 'cleanup');
        info(`cleaned up ${((Date.now() - killed) / 1000).toFixed(0)} s after killing the browser`);
    },

    async tabClose(browser) {
        const sender = await newPage(browser, 'admin', { camera: {} });
        const token = await lib.token('viewer');
        await lib.goLive(sender);
        await lib.waitForChannel(token);
        const closed = Date.now();
        await sender.close();
        await lib.waitUntil(async () => ingestProcesses() === 0 && await gone(token), 60000, 'cleanup');
        info(`cleaned up ${((Date.now() - closed) / 1000).toFixed(0)} s after closing the tab`);
    },

    async serverRestart(browser) {
        const sender = await newPage(browser, 'admin', { camera: {} });
        let token = await lib.token('viewer');
        await lib.goLive(sender);
        await lib.waitForChannel(token);
        docker('restart', CONTAINER);
        const message = sender.locator('#liveCamPage [data-id="message"]:visible');
        await message.waitFor({ timeout: 60000 });
        info(`sender shows: "${await message.textContent()}"`);
        await serverReady();
        token = await lib.token('viewer');
        assert(await gone(token), 'no leftover channel');
        assert.strictEqual(ingestProcesses(), 0);
        await lib.goLive(sender);
        await lib.waitForChannel(token);
        await lib.stopBroadcast(sender);
        await lib.waitUntil(() => gone(token), 30000, 'channel removal');
    },

    async serverKill(browser) {
        const sender = await newPage(browser, 'admin', { camera: {} });
        await lib.goLive(sender);
        await lib.waitForChannel(await lib.token('viewer'));
        docker('kill', CONTAINER);
        docker('start', CONTAINER);
        await serverReady();
        const token = await lib.token('viewer');
        await lib.waitUntil(() => gone(token), 15000, 'removal of the crashed channel');
        assert.strictEqual(ingestProcesses(), 0);
    },

    async restartTenTimes(browser) {
        const sender = await newPage(browser, 'admin', { camera: {} });
        const token = await lib.token('viewer');
        await lib.openLiveCam(sender);
        const times = [];
        for (let i = 0; i < 10; i++) {
            await sender.click('#liveCamPage [data-id="enable"]');
            await sender.click('#liveCamPage [data-id="go"]');
            const start = Date.now();
            await lib.waitForChannel(token);
            times.push(((Date.now() - start) / 1000).toFixed(1));
            await lib.stopBroadcast(sender);
        }
        info('seconds until the channel appeared:', times.join(' '));
        await lib.waitUntil(() => gone(token), 15000, 'channel removal');
        assert.strictEqual(ingestProcesses(), 0);
    },

    async insecure(browser) {
        const ip = docker('inspect', '-f', '{{range .NetworkSettings.Networks}}{{.IPAddress}}{{end}}', CONTAINER).trim();
        const base = `http://${ip}:8096`;
        const page = await (await browser.newContext({ locale: 'de-DE' })).newPage();
        await lib.login(page, 'admin', base);
        await lib.openLiveCam(page, base);
        const text = await page.textContent('#liveCamPage [data-id="blocked"]');
        info(`message: "${text}"`);
        assert(/HTTPS/.test(text) && !/undefined/.test(text));
        assert(await page.locator('#liveCamPage [data-id="enable"]').isHidden());
    },

    async permissions() {
        const admin = await lib.token('admin');
        const viewer = await lib.token('viewer');
        const json = body => ({ method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) });
        const start = json({ Title: 'x', MimeType: 'video/webm', Width: 640, Height: 480, HasAudio: true });
        const requests = [
            ['GET status', '/LiveCam/Status', {}],
            ['POST start', '/LiveCam/Broadcasts', start],
            ['POST chunk', '/LiveCam/Broadcasts/abc/Chunks/0', { method: 'POST', headers: { 'Content-Type': 'application/octet-stream' }, body: 'x' }],
            ['DELETE', '/LiveCam/Broadcasts/abc', { method: 'DELETE' }]
        ];
        for (const [name, path, options] of requests) {
            const anonymous = (await lib.call(path, null, options)).status;
            const forbidden = (await lib.call(path, viewer, options)).status;
            info(`${name}: anonymous ${anonymous}, user without permission ${forbidden}`);
            assert.strictEqual(anonymous, 401);
            assert.strictEqual(forbidden, 403);
        }

        // An allowed non-administrator may broadcast, but cannot touch someone else's broadcast.
        const viewerId = (await (await lib.call('/Users/Me', viewer)).json()).Id;
        const config = await (await lib.call(`/Plugins/${PLUGIN_ID}/Configuration`, admin)).json();
        config.BroadcasterUserIds = [];
        config.MaxBroadcasts = 1;
        const save = c => lib.call(`/Plugins/${PLUGIN_ID}/Configuration`, admin, json(c));
        await save({ ...config, BroadcasterUserIds: [viewerId] });
        const started = await (await lib.call('/LiveCam/Broadcasts', admin, start)).json();
        const chunk = requests[2][2];
        assert.strictEqual((await lib.call(`/LiveCam/Broadcasts/${started.Id}/Chunks/0`, viewer, chunk)).status, 403);
        assert.strictEqual((await lib.call(`/LiveCam/Broadcasts/${started.Id}`, viewer, { method: 'DELETE' })).status, 403);
        assert((await (await lib.call('/LiveCam/Status', viewer)).json()).Broadcasts?.every(b => !b.Id) ?? true, 'no id for others');
        assert.strictEqual((await lib.call('/LiveCam/Broadcasts', viewer, start)).status, 409);
        await lib.call(`/LiveCam/Broadcasts/${started.Id}`, admin, { method: 'DELETE' });
        const own = await lib.call('/LiveCam/Broadcasts', viewer, start);
        assert.strictEqual(own.status, 200);
        await lib.call(`/LiveCam/Broadcasts/${(await own.json()).Id}`, viewer, { method: 'DELETE' });
        await save({ ...config, MaxBroadcasts: 3 });
    },

    async secondSender(browser) {
        const admin = await lib.token('admin');
        const setLimit = async max => {
            const config = await (await lib.call(`/Plugins/${PLUGIN_ID}/Configuration`, admin)).json();
            await lib.call(`/Plugins/${PLUGIN_ID}/Configuration`, admin, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ ...config, MaxBroadcasts: max }) });
        };
        await setLimit(1);
        const first = await newPage(browser, 'admin', { camera: {} });
        const second = await newPage(browser, 'admin', { camera: {} });
        await lib.goLive(first);
        await lib.waitForChannel(await lib.token('viewer'));
        await lib.openLiveCam(second);
        await second.click('#liveCamPage [data-id="enable"]');
        const note = second.locator('#liveCamPage [data-id="other"]');
        await note.waitFor();
        info(`second sender sees: "${(await note.locator('span').first().textContent()).trim()}"`);
        assert(await second.isDisabled('#liveCamPage [data-id="go"]'));
        await sleep(3000);
        assert(await first.isVisible('#liveCamPage [data-id="stop"]'), 'first one is still live');
        await lib.stopBroadcast(first);
        await setLimit(3);
    },

    async navigateWhileLive(browser) {
        const sender = await newPage(browser, 'admin', { camera: {} });
        const token = await lib.token('viewer');
        await lib.goLive(sender);
        await sender.evaluate(() => { location.hash = '#/home'; });
        await sleep(40000); // longer than the idle timeout
        const status = await (await lib.call('/LiveCam/Status', await lib.token())).json();
        assert(status.Broadcasts.length === 1, 'still live after leaving the page');
        await sender.getByText('zurück zu LiveCam').or(sender.getByText('back to LiveCam')).click();
        await lib.stopBroadcast(sender);
        await lib.waitUntil(() => gone(token), 30000, 'channel removal');
    }
};

(async () => {
    const names = process.argv.length > 2 ? process.argv.slice(2) : Object.keys(cases);
    let failed = 0;
    for (const name of names) {
        const browser = await lib.launch();
        try {
            await cases[name](browser);
            console.log(`PASS ${name}`);
        } catch (error) {
            failed++;
            console.log(`FAIL ${name}: ${error.message.split('\n').slice(0, 4).join(' | ')}`);
            // Do not let a broken case spill into the next one.
            const admin = await lib.token().catch(() => null);
            const status = admin && await (await lib.call('/LiveCam/Status', admin)).json();
            if (status?.Broadcasts.length) for (const b of status.Broadcasts) await lib.call(`/LiveCam/Broadcasts/${b.Id}`, admin, { method: 'DELETE' });
        } finally {
            await browser.close().catch(() => {});
        }
    }
    process.exit(failed ? 1 : 0);
})();
