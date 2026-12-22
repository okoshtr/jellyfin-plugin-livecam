// Feasibility check: broadcaster -> plugin -> Live TV channel -> playback in Jellyfin web.
const lib = require('./lib');

(async () => {
    const browser = await lib.launch();
    const sender = await browser.newContext();
    await lib.installClockCamera(sender);
    const senderPage = await sender.newPage();
    senderPage.on('console', m => m.type() === 'error' && console.log('sender:', m.text()));
    await lib.login(senderPage, 'admin');
    const viewerToken = await lib.token('viewer');
    console.log('channel before:', !!await lib.findChannel(viewerToken));

    const viewerPage = await (await browser.newContext()).newPage();
    viewerPage.on('console', m => m.type() === 'error' && console.log('viewer:', m.text()));
    await lib.login(viewerPage, 'viewer');

    const started = Date.now();
    await lib.goLive(senderPage);
    const channel = await lib.waitForChannel(viewerToken);
    console.log('channel visible after', (Date.now() - started) / 1000, 's');

    await lib.play(viewerPage, channel);
    const picture = await lib.waitForPicture(viewerPage);
    console.log('picture after click', picture.seconds, 's, latency', picture.latency);
    const samples = [];
    for (let i = 0; i < 15; i++) {
        await viewerPage.waitForTimeout(1000);
        samples.push(await lib.sampleLatency(viewerPage));
    }
    console.log('latency samples', samples.join(' '));
    await viewerPage.screenshot({ path: process.env.SHOT || '/tmp/viewer.png' });

    await senderPage.click('#liveCamPage [data-id="stop"]');
    const stopped = Date.now();
    await viewerPage.waitForTimeout(3000);
    console.log('channel after stop:', !!await lib.findChannel(viewerToken));
    for (let i = 0; i < 20; i++) {
        await viewerPage.waitForTimeout(3000);
        const s = await viewerPage.evaluate(() => {
            const v = document.querySelector('video');
            return { video: !!v, time: v?.currentTime, url: location.hash, dialog: document.querySelector('.dialog')?.innerText };
        });
        console.log((Date.now() - stopped) / 1000, JSON.stringify(s));
        if (!s.video || s.dialog) break;
    }
    await viewerPage.waitForTimeout(5000);
    console.log('channel finally:', !!await lib.findChannel(viewerToken));
    await viewerPage.screenshot({ path: (process.env.SHOT || '/tmp/viewer.png').replace('.png', '-after.png') });
    await browser.close();
})().catch(e => { console.error(e); process.exit(1); });
