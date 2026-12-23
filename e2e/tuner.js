// An existing M3U tuner must keep working (channels, playback, recording) and uninstalling the
// plugin must remove the LiveCam channel and leave a clean server. Run on a fresh setup.sh server.
const assert = require('node:assert');
const fs = require('node:fs');
const path = require('node:path');
const http = require('node:http');
const { execFileSync, spawn } = require('node:child_process');
const lib = require('./lib');

const CONTAINER = process.env.JF_CONTAINER || 'livecam-jf';
const work = path.join(__dirname, '.work', CONTAINER);
const docker = (...args) => execFileSync('docker', args, { encoding: 'utf8' });
const json = body => ({ method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) });
const ready = () => lib.waitUntil(() => lib.token('viewer').then(() => true, () => false), 90000, 'server');

// A tiny "IPTV provider": an endless MPEG-TS stream produced by ffmpeg.
const provider = http.createServer((req, res) => {
    res.writeHead(200, { 'Content-Type': 'video/mp2t' });
    const ffmpeg = spawn('ffmpeg', ['-loglevel', 'error', '-re', '-f', 'lavfi', '-i', 'testsrc=size=640x360:rate=25',
        '-f', 'lavfi', '-i', 'sine', '-c:v', 'libx264', '-preset', 'ultrafast', '-g', '50', '-c:a', 'aac', '-f', 'mpegts', 'pipe:1']);
    ffmpeg.stdout.pipe(res);
    res.on('close', () => ffmpeg.kill('SIGKILL'));
});

async function channels(token) {
    const items = (await (await lib.call('/LiveTv/Channels', token)).json()).Items;
    return items.map(c => `${c.Name}:${c.Id}`).sort();
}

async function playTuner(token) {
    const channel = (await (await lib.call('/LiveTv/Channels', token)).json()).Items.find(c => c.Name === 'Test TV');
    const userId = (await (await lib.call('/Users/Me', token)).json()).Id;
    const info = await (await lib.call(`/Items/${channel.Id}/PlaybackInfo`, token, json({ UserId: userId, AutoOpenLiveStream: true }))).json();
    const source = info.MediaSources[0];
    const stream = await lib.call(`/Videos/${channel.Id}/stream.ts?static=true&mediaSourceId=${source.Id}&liveStreamId=${source.LiveStreamId}`, token);
    const reader = stream.body.getReader();
    let bytes = 0;
    while (bytes < 200000) bytes += (await reader.read()).value.length;
    await reader.cancel();
    await lib.call(`/LiveStreams/Close?liveStreamId=${source.LiveStreamId}`, token, { method: 'POST' });
    return { channel, bytes };
}

(async () => {
    await new Promise(r => provider.listen(8555, '0.0.0.0', r));
    const gateway = docker('inspect', '-f', '{{range .NetworkSettings.Networks}}{{.Gateway}}{{end}}', CONTAINER).trim();
    fs.writeFileSync(path.join(work, 'config', 'test.m3u'), `#EXTM3U\n#EXTINF:-1 tvg-id="test",Test TV\nhttp://${gateway}:8555/test.ts\n`);
    const admin = await lib.token();
    assert.strictEqual((await lib.call('/LiveTv/TunerHosts', admin, json({ Type: 'm3u', Url: '/config/test.m3u' }))).status, 200);
    const tasks = async () => (await (await lib.call('/ScheduledTasks', admin)).json()).find(t => t.Key === 'RefreshGuide');
    const refreshGuide = async () => {
        const before = (await tasks()).LastExecutionResult?.EndTimeUtc;
        await lib.call(`/ScheduledTasks/Running/${(await tasks()).Id}`, admin, { method: 'POST' });
        await lib.waitUntil(async () => (await tasks()).LastExecutionResult?.EndTimeUtc !== before && (await tasks()).State === 'Idle', 60000, 'guide');
    };
    await refreshGuide();
    const before = await channels(admin);
    assert.strictEqual(before.length, 1);
    await playTuner(admin);

    const browser = await lib.launch();
    const context = await browser.newContext();
    await lib.installClockCamera(context);
    const sender = await context.newPage();
    await lib.login(sender, 'admin');
    await lib.goLive(sender);
    await lib.waitForChannel(admin);
    const during = await channels(admin);
    assert.strictEqual(during.length, 2);
    assert(during.includes(before[0]));
    // A guide refresh in the middle of a broadcast must keep both channels, without duplicates.
    await refreshGuide();
    assert.deepStrictEqual(await channels(admin), during);
    const { channel } = await playTuner(admin);

    // Recording from the tuner still works.
    const defaults = await (await lib.call('/LiveTv/Timers/Defaults', admin)).json();
    const start = new Date();
    const timer = { ...defaults, ChannelId: channel.Id, ServiceName: 'Emby', Name: 'rec test', StartDate: start.toISOString(), EndDate: new Date(+start + 30000).toISOString() };
    assert.strictEqual((await lib.call('/LiveTv/Timers', admin, json(timer))).status, 204);
    const recordings = path.join(work, 'config', 'data', 'livetv', 'recordings');
    const recorded = () => fs.existsSync(recordings) && fs.readdirSync(recordings, { recursive: true }).some(f => f.endsWith('.ts') && fs.statSync(path.join(recordings, f)).size > 100000);
    await lib.waitUntil(async () => recorded(), 40000, 'recording');
    await lib.stopBroadcast(sender);
    await lib.waitUntil(async () => (await channels(admin)).length === 1, 30000, 'removal');
    assert.deepStrictEqual(await channels(admin), before);
    console.log('PASS existing tuner: channels, playback, recording and guide refresh unaffected');

    // Let the recording end first: a restart would resume it and it would compete for the tuner stream.
    await lib.waitUntil(async () => (await (await lib.call('/LiveTv/Timers', admin)).json()).Items.every(t => t.Status !== 'InProgress'), 60000, 'recording end');

    // Uninstall while live, then restart.
    await lib.goLive(sender);
    await lib.waitForChannel(admin);
    await browser.close();
    const plugin = (await (await lib.call('/Plugins', admin)).json()).find(p => p.Name === 'LiveCam');
    const removed = await lib.call(`/Plugins/${plugin.Id}/${plugin.Version}`, admin, { method: 'DELETE' });
    assert.strictEqual(removed.status, 204);
    const restartedAt = new Date().toISOString();
    docker('restart', CONTAINER);
    await ready();
    assert(!fs.existsSync(path.join(work, 'config', 'plugins', 'LiveCam')), 'plugin folder gone');
    const after = await lib.token();
    assert.deepStrictEqual(await channels(after), before);
    await playTuner(after);
    const log = docker('logs', '--since', restartedAt, CONTAINER);
    assert(!/LiveCam.*(ERR|Exception)|\[ERR\].*LiveCam/i.test(log), 'clean start');
    console.log('PASS uninstall: channel gone, server starts cleanly, tuner still works');
    provider.close();
    process.exit(0);
})().catch(e => { console.error("FAIL", e.stack); process.exit(1); });
