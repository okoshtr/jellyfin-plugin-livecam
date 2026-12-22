// Broadcast and watch through an HTTPS reverse proxy, at the root and under a base URL.
// Needs: setup.sh, setup.sh livecam-base 8097 and Caddy with e2e/Caddyfile.
const assert = require('node:assert');
const { execFileSync } = require('node:child_process');
const lib = require('./lib');

async function setBaseUrl() {
    const direct = 'http://localhost:8097';
    const admin = await lib.token('admin', direct);
    const config = await (await lib.call('/System/Configuration/network', admin, {}, direct)).json();
    config.BaseUrl = '/jellyfin';
    await lib.call('/System/Configuration/network', admin, {
        method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(config)
    }, direct);
    execFileSync('docker', ['restart', 'livecam-base']);
    await lib.waitUntil(() => lib.token('viewer', `${direct}/jellyfin`).then(() => true, () => false), 90000, 'server');
}

(async () => {
    process.env.NODE_TLS_REJECT_UNAUTHORIZED = '0'; // Caddy's internal test CA
    await setBaseUrl();
    for (const base of ['https://localhost:8443', 'https://localhost:8444/jellyfin']) {
        const browser = await lib.launch();
        const pages = [];
        for (const [user, camera] of [['admin', true], ['viewer', false]]) {
            const context = await browser.newContext({ ignoreHTTPSErrors: true });
            if (camera) await lib.installClockCamera(context);
            const page = await context.newPage();
            await lib.login(page, user, base);
            pages.push(page);
        }
        const [sender, viewer] = pages;
        const statuses = [];
        sender.on('response', r => r.url().includes('/LiveCam/') && statuses.push(r.status()));
        const token = await lib.token('viewer', base);
        await lib.goLive(sender, base);
        const channel = await lib.waitForChannel(token, base);
        await lib.play(viewer, channel, base);
        await lib.waitForPicture(viewer, 30000);
        await viewer.waitForTimeout(5000);
        const latency = await lib.sampleLatency(viewer);
        await lib.stopBroadcast(sender);
        await lib.waitUntil(async () => !await lib.findChannel(token, base), 30000, 'removal');
        assert(statuses.length > 20 && statuses.every(s => s < 300), `requests: ${[...new Set(statuses)]}`);
        console.log(`PASS ${base}: latency ${latency.toFixed(1)} s, ${statuses.length} requests all successful`);
        await browser.close();
    }
})().catch(e => { console.error('FAIL', e.message); process.exit(1); });
