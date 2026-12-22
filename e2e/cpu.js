// CPU time of the capture ffmpeg while broadcasting, per quality preset.
// Y4M=<file> feeds Chrome's fake camera with that video instead of the clock canvas.
const { execFileSync } = require('node:child_process');
const lib = require('./lib');
const sh = cmd => execFileSync('docker', ['exec', process.env.JF_CONTAINER || 'livecam-jf', 'sh', '-c', cmd], { encoding: 'utf8' });
// utime + stime in clock ticks (100 per second) and resident memory of the ffmpeg reading from the browser.
const sample = () => sh('for p in /proc/[0-9]*; do if grep -q "pipe:0" $p/cmdline 2>/dev/null && grep -q ffmpeg $p/comm 2>/dev/null; then awk \'{print $14+$15}\' $p/stat; awk \'/VmRSS/{print $2}\' $p/status; fi; done').trim().split('\n').map(Number);

(async () => {
    for (const quality of ['480', '720', '1080']) {
        const browser = await lib.launch(process.env.Y4M ? [`--use-file-for-fake-video-capture=${process.env.Y4M}`] : []);
        const context = await browser.newContext();
        if (!process.env.Y4M) await lib.installClockCamera(context);
        const page = await context.newPage();
        await lib.login(page, 'admin');
        await lib.openLiveCam(page);
        await page.selectOption('#liveCamPage [data-id="quality"]', quality);
        await page.click('#liveCamPage [data-id="enable"]');
        await page.click('#liveCamPage [data-id="go"]');
        await page.waitForTimeout(10000);
        const [t1] = sample();
        await page.waitForTimeout(20000);
        const [t2, rss] = sample();
        console.log(`${quality}p: ${((t2 - t1) / 100 / 20 * 100).toFixed(0)} % of one core, ${(rss / 1024).toFixed(0)} MB`);
        await lib.stopBroadcast(page);
        await browser.close();
    }
})();
