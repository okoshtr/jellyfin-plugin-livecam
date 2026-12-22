// Screenshots of the plugin pages: desktop and phone width, dark and light theme.
// Usage: node screenshots.js <output-dir>
const lib = require('./lib');
const out = process.argv[2] || '.work/shots';

(async () => {
    require('node:fs').mkdirSync(out, { recursive: true });
    const browser = await lib.launch();
    for (const theme of ['dark', 'light']) {
        for (const [size, viewport] of [['desktop', { width: 1280, height: 900 }], ['phone', { width: 390, height: 844 }]]) {
            const context = await browser.newContext({ viewport, locale: 'de-DE' });
            await lib.installClockCamera(context);
            const page = await context.newPage();
            await lib.login(page, 'admin');
            // The dashboard theme is a server side display preference.
            const token = await lib.token('admin');
            const { Id } = await (await lib.call('/Users/Me', token)).json();
            const path = `/DisplayPreferences/usersettings?userId=${Id}&client=emby`;
            const prefs = await (await lib.call(path, token)).json();
            Object.assign(prefs.CustomPrefs, { dashboardTheme: theme, appTheme: theme });
            await lib.call(path, token, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(prefs) });
            await page.reload();
            const shot = name => page.screenshot({ path: `${out}/${name}-${size}-${theme}.png` });
            await lib.openLiveCam(page);
            await page.waitForTimeout(1000);
            await shot('1-off');
            await page.fill('#liveCamPage [data-id="title"]', 'Grillabend <b>live</b>');
            await page.click('#liveCamPage [data-id="enable"]');
            await page.click('#liveCamPage [data-id="go"]');
            await page.waitForTimeout(7000);
            await shot('2-live');
            await page.evaluate(() => document.querySelector('#liveCamPage [data-id="stop"]').scrollIntoView({ block: 'center' }));
            await shot('3-live-scrolled');
            if (size === 'desktop' && theme === 'dark') {
                const channel = await lib.waitForChannel(await lib.token('viewer'));
                await page.goto(`${lib.URL_BASE}/web/#/livetv?tab=3`);
                await page.waitForTimeout(3000);
                await shot('5-channels');
                await page.goto(`${lib.URL_BASE}/web/#/details?id=${channel.Id}&serverId=${channel.ServerId}`);
                await page.waitForTimeout(3000);
                await shot('6-channel');
                await lib.openLiveCam(page);
            }
            await lib.stopBroadcast(page);
            await page.goto(`${lib.URL_BASE}/web/#/configurationpage?name=LiveCamSettings`);
            await page.waitForTimeout(2500);
            await shot('4-settings');
            await context.close();
        }
    }
    await browser.close();
})();
