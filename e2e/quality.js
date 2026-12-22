// Higher resolutions and frame rates, and the fallback when the graphics card encoder is missing.
const assert = require('node:assert');
const { execFileSync } = require('node:child_process');
const lib = require('./lib');

const CONTAINER = process.env.JF_CONTAINER || 'livecam-jf';
const CONFIG = '/Plugins/7b0c7a523a1f4f0a9d2e5c6b1a9e4d31/Configuration';

async function run(quality, fps, encoder, bitrate = '') {
    const admin = await lib.token();
    const config = await (await lib.call(CONFIG, admin)).json();
    config.VideoEncoder = encoder;
    await lib.call(CONFIG, admin, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(config) });

    const browser = await lib.launch();
    try {
        const context = await browser.newContext();
        await lib.installClockCamera(context);
        const sender = await context.newPage();
        await lib.login(sender, 'admin');
        await lib.openLiveCam(sender);
        await sender.selectOption('#liveCamPage [data-id="quality"]', quality);
        await sender.selectOption('#liveCamPage [data-id="fps"]', fps);
        await sender.fill('#liveCamPage [data-id="bitrate"]', bitrate);
        await sender.click('#liveCamPage [data-id="enable"]');
        await sender.click('#liveCamPage [data-id="go"]');
        const token = await lib.token('viewer');
        const channel = await lib.waitForChannel(token);
        const viewer = await (await browser.newContext()).newPage();
        await lib.login(viewer, 'viewer');
        await lib.play(viewer, channel);
        await lib.waitForPicture(viewer, 40000);
        await viewer.waitForTimeout(12000);
        const latency = await lib.sampleLatency(viewer);
        const shown = await sender.textContent('#liveCamPage [data-id="format"]');
        const command = execFileSync('docker', ['top', CONTAINER, '-eo', 'pid,args'], { encoding: 'utf8' }).split('\n').find(l => l.includes('pipe:0'));
        const size = await viewer.evaluate(() => { const v = document.querySelector('video'); return `${v.videoWidth}x${v.videoHeight}`; });
        console.log(`${quality}p${fps} (${encoder} chosen): page shows "${shown}", viewer video ${size}, latency ${latency?.toFixed(1)} s`);
        assert(command.includes(`fps=${fps},`) && command.includes('libx264'));
        assert(latency !== null && latency < 15);
        if (bitrate) assert(command.includes(`-b:v ${bitrate * 1e6} `) && shown.includes(`${bitrate} Mbit/s`));
        await lib.stopBroadcast(sender);
        await lib.waitUntil(async () => !await lib.findChannel(token), 30000, 'removal');
        return true;
    } catch (error) {
        console.log(`FAIL ${quality}p${fps} ${encoder}: ${error.message.split('\n')[0]}`);
        const status = await (await lib.call('/LiveCam/Status', await lib.token())).json();
        if (status.BroadcastId) await lib.call(`/LiveCam/Broadcasts/${status.BroadcastId}`, await lib.token(), { method: 'DELETE' });
        return false;
    } finally {
        await browser.close();
    }
}

(async () => {
    const results = [
        await run('720', '60', 'nvenc'),
        await run('1080', '60', 'software'),
        await run('1440', '30', 'qsv'),
        await run('720', '120', 'software'),
        await run('2160', '30', 'software'),
        await run('1080', '30', 'qsv', '25')
    ];
    console.log(results.every(Boolean) ? 'PASS quality' : 'FAIL quality');
    process.exit(results.every(Boolean) ? 0 : 1);
})();
