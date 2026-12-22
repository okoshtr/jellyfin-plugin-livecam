// Recording by viewers, the "I am live" message and the broadcast page outside the dashboard.
const assert = require('node:assert');
const { execFileSync } = require('node:child_process');
const lib = require('./lib');

const CONTAINER = process.env.JF_CONTAINER || 'livecam-jf';
const CONFIG = '/Plugins/7b0c7a523a1f4f0a9d2e5c6b1a9e4d31/Configuration';
const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));
const json = async (path, token, options) => (await lib.call(path, token, options)).json();
const post = (path, token, body) => lib.call(path, token, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) });
const inside = command => execFileSync('docker', ['exec', CONTAINER, 'sh', '-c', command], { encoding: 'utf8' }).trim();
const FILES = 'ls /config/data/livetv/recordings/*/*.ts 2>/dev/null || true';

async function userByName(admin, name) {
    return (await json('/Users', admin)).find(u => u.Name === name);
}

async function setPolicy(admin, name, changes) {
    const user = await userByName(admin, name);
    const response = await post(`/Users/${user.Id}/Policy`, admin, { ...user.Policy, ...changes });
    assert(response.ok, `policy ${response.status}`);
}

async function configure(admin, changes) {
    await post(CONFIG, admin, { ...await json(CONFIG, admin), ...changes });
}

async function recordProgram(token, channel) {
    const programs = await json(`/LiveTv/Programs?channelIds=${channel.Id}`, token);
    const program = programs.Items[0];
    const defaults = await json(`/LiveTv/Timers/Defaults?programId=${program.Id}`, token);
    const response = await post('/LiveTv/Timers', token, defaults);
    return { program, status: response.status };
}

(async () => {
    const admin = await lib.token();
    const results = [];
    const test = async (name, run) => {
        try {
            await run();
            console.log(`PASS ${name}`);
            results.push(true);
        } catch (error) {
            console.log(`FAIL ${name}: ${error.message.split('\n').slice(0, 3).join(' ')}`);
            results.push(false);
        }
    };

    await setPolicy(admin, 'viewer', { EnableLiveTvManagement: true });
    await setPolicy(admin, 'viewer2', { EnableLiveTvManagement: false });
    await configure(admin, { AllowRecording: false, BroadcasterUserIds: [] });

    const browser = await lib.launch();
    const context = await browser.newContext();
    await lib.installClockCamera(context);
    const sender = await context.newPage();
    await lib.login(sender, 'admin');

    const viewerContext = await browser.newContext();
    const viewerPage = await viewerContext.newPage();
    await lib.login(viewerPage, 'viewer');
    const viewer = await lib.token('viewer');

    await lib.openLiveCam(sender);
    await sender.check('#liveCamPage [data-id="notify"]', { force: true });

    await test('announcement reaches an active viewer', async () => {
        await sender.click('#liveCamPage [data-id="enable"]');
        await sender.click('#liveCamPage [data-id="go"]');
        await viewerPage.getByText(/(is live now under Live TV|ist jetzt live unter Live-TV)/).first().waitFor({ timeout: 30000 });
    });
    const channel = await lib.waitForChannel(viewer);

    await test('recording is rejected while disabled', async () => {
        const { status } = await recordProgram(viewer, channel);
        assert(status >= 400, `status ${status}`);
        assert.strictEqual(inside(FILES), '');
    });

    await configure(admin, { AllowRecording: true });

    await test('a user without recording rights cannot record', async () => {
        const viewer2 = await lib.token('viewer2');
        const { status } = await recordProgram(viewer2, channel);
        assert.strictEqual(status, 403);
        assert.strictEqual(inside(FILES), '');
    });

    await test('the record button in the web client starts and stops a recording', async () => {
        await lib.play(viewerPage, channel);
        await lib.waitForPicture(viewerPage, 40000);
        await viewerPage.mouse.move(300, 300);
        await viewerPage.mouse.move(400, 400);
        await viewerPage.locator('.btnRecord:visible').click();
        await lib.waitUntil(async () => (await json('/LiveTv/Timers', viewer)).Items.length === 1, 10000, 'timer');
        await sender.getByText(/Being recorded|Wird aufgenommen/).waitFor({ timeout: 15000 });
        const program = (await json(`/LiveTv/Programs?channelIds=${channel.Id}&userId=${(await userByName(admin, 'viewer')).Id}`, viewer)).Items[0];
        assert(program.TimerId, 'programme is not marked as recording');
        await sleep(12000);
        await viewerPage.mouse.move(300, 300);
        await viewerPage.mouse.move(400, 400);
        await viewerPage.locator('.btnRecord:visible').click();
        await viewerPage.getByRole('button', { name: /^(Cancel Recording|Aufnahme abbrechen)$/i }).click();
        await lib.waitUntil(async () => (await json('/LiveTv/Timers', viewer)).Items.length === 0, 10000, 'timer removed');
        const file = inside(FILES);
        const probe = inside(`/usr/lib/jellyfin-ffmpeg/ffprobe -v error -show_entries format=duration:stream=codec_name -of csv=p=0 "${file}"`);
        console.log(`      recorded: ${probe.replace(/\n/g, ' ')}`);
        assert(probe.includes('h264') && probe.includes('aac') && Number(probe.split('\n').pop()) > 8);
        const size = inside(`stat -c %s "${file}"`);
        await sleep(3000);
        assert.strictEqual(inside(`stat -c %s "${file}"`), size, 'file still growing');
    });

    await test('the end of the broadcast closes a running recording, which then plays from the library', async () => {
        await sleep(1500);
        const { status } = await recordProgram(viewer, channel);
        assert(status < 300, `status ${status}`);
        await sleep(8000);
        await lib.stopBroadcast(sender);
        await sleep(3000);
        assert.strictEqual((await json('/LiveTv/Timers', viewer)).Items.length, 0);
        assert.strictEqual(inside(FILES).split('\n').length, 2);
        let items = [];
        await lib.waitUntil(async () => {
            items = (await json(`/Items?userId=${(await userByName(admin, 'viewer')).Id}&recursive=true&includeItemTypes=Video,Movie&fields=Path`, viewer)).Items;
            return items.length >= 2;
        }, 150000, 'recordings in the library');
        // Jellyfin rescans the folder about a minute later; both recordings must survive that.
        await sleep(100000);
        items = (await json(`/Items?userId=${(await userByName(admin, 'viewer')).Id}&recursive=true&includeItemTypes=Video,Movie&fields=Path`, viewer)).Items;
        console.log(`      library: ${items.map(i => i.Name).join(' | ')}`);
        assert.strictEqual(items.length, 2);
        const playback = await json(`/Items/${items[0].Id}/PlaybackInfo?userId=${(await userByName(admin, 'viewer')).Id}`, viewer);
        assert(playback.MediaSources[0].MediaStreams.some(s => s.Codec === 'h264'));
    });

    await test('a permitted non-administrator broadcasts from LiveCam/App', async () => {
        const user = await userByName(admin, 'viewer3');
        await configure(admin, { BroadcasterUserIds: [user.Id] });
        const own = await browser.newContext({ viewport: { width: 390, height: 844 }, colorScheme: 'dark' });
        await lib.installClockCamera(own);
        const page = await own.newPage();
        await page.goto(`${lib.URL_BASE}/LiveCam/App`);
        await page.locator('#lc-signin').waitFor();
        await lib.login(page, 'viewer3');
        await page.goto(`${lib.URL_BASE}/LiveCam/App/`);
        await page.click('#liveCamPage [data-id="enable"]');
        await page.click('#liveCamPage [data-id="go"]');
        await lib.waitForChannel(viewer);
        await sleep(4000);
        if (process.env.SHOTS) await page.screenshot({ path: `${process.env.SHOTS}/app-phone-dark.png`, fullPage: true });
        await lib.stopBroadcast(page);
        await lib.waitUntil(async () => !await lib.findChannel(viewer), 30000, 'removal');

        await configure(admin, { BroadcasterUserIds: [] });
        await page.reload();
        await page.getByText(/not allowed to broadcast|darfst nicht senden/).waitFor({ timeout: 10000 });
    });

    await browser.close();
    console.log(results.every(Boolean) ? 'PASS features' : 'FAIL features');
    process.exit(results.every(Boolean) ? 0 : 1);
})();
