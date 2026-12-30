# LiveCam for Jellyfin

![LiveCam](images/cover.png)

| Broadcast page | Viewer | Settings |
|---|---|---|
| ![Broadcast page](images/broadcast.jpg) | ![Viewer](images/viewer.jpg) | ![Settings](images/settings.jpg) |

Stream your webcam from the browser to the users of your Jellyfin server. Open **LiveCam** in Jellyfin,
pick camera and microphone, press **Go live**, and your users find the stream under **Live TV** in their
normal Jellyfin app. Press **End broadcast** and it is gone.

No extra streaming server, no open ports, no M3U files, no restart to go live. The plugin uses the ffmpeg
that ships with Jellyfin. The interface is available in English and German.

> This plugin was written by an AI coding assistant (Claude) under the direction of the repository owner. It is
> not affiliated with or endorsed by the Jellyfin project. Use it at your own risk.

> [!IMPORTANT]
> **Everyone with Live TV access on your server can watch a running broadcast.** To restrict this, turn
> off "Allow Live TV access" for individual users in their Jellyfin profile. If you allow recording, users
> with recording rights can also keep a copy.

## Requirements

* Jellyfin **12.4** or later 12.x.
* **HTTPS** (or `localhost`) for the broadcaster. Browsers do not give web pages the camera over plain
  `http://192.168.x.x:8096`. Use a reverse proxy with a certificate, or broadcast from a browser on the
  server itself via `http://localhost:8096`. Viewers are not affected. See [Broadcasting over http](#broadcasting-over-http)
  if you want to use the plain address anyway. OBS can send over `http` without any of this.
* A current Chrome, Edge, Firefox or Safari for broadcasting. Chrome and Firefox are tested.
* Administrator account for broadcasting (see [Settings](#settings)).

## Install

Get `LiveCam_<version>.zip` from a release, or build it yourself with `./package.sh` (needs Docker).
Create a folder `LiveCam` inside Jellyfin's plugin folder, unzip the files into it and restart Jellyfin.

| Installation | Plugin folder |
|---|---|
| Docker (official image) | `<your config volume>/plugins/LiveCam/` |
| Linux packages | `/var/lib/jellyfin/plugins/LiveCam/` |
| Windows service | `C:\ProgramData\Jellyfin\Server\plugins\LiveCam\` |
| Windows tray app | `%LOCALAPPDATA%\jellyfin\plugins\LiveCam\` |

Docker example:

```bash
mkdir -p /path/to/config/plugins/LiveCam
unzip LiveCam_0.6.0.0.zip -d /path/to/config/plugins/LiveCam
docker restart jellyfin
```

On Linux packages, make sure the Jellyfin user can write there
(`sudo chown -R jellyfin:jellyfin /var/lib/jellyfin/plugins/LiveCam`), then `sudo systemctl restart jellyfin`.

### Install from the plugin catalogue

Add this under *Dashboard → Plugins → Manage repositories*, install LiveCam from the catalogue and restart:

```
https://raw.githubusercontent.com/okoshtr/jellyfin-plugin-livecam/main/manifest.json
```

This only works when the repository (manifest and release files) is **publicly reachable** and a release
exists. Pushing a tag `v<version>` matching `build.yaml` runs the release workflow.

## Broadcasting

1. Open the dashboard menu and choose **LiveCam**. Broadcasters who are not administrators open
   `https://your-server/LiveCam/App` instead (see below).
2. Press **Turn camera on**, choose camera, microphone, title and quality. The camera never starts by itself.
3. Press **Go live**. The channel appears a few seconds later. With "Tell active users that I am live",
   other users who are active in a client that can show messages get a short note.
4. You may leave the page and use Jellyfin; a red **LIVE** button stays visible and leads back.
   Closing the tab ends the broadcast.
5. Press **End broadcast**. Camera and microphone are released, viewers' playback stops.

### Screen or window instead of a camera

Choose *Source → Screen or window* and press **Share screen**; the browser asks what to share. The selected
microphone is added. Chrome and Edge can additionally send the computer's sound (tick it in the browser's
dialog; whole-screen sound needs Windows). Firefox cannot. Phones cannot share their screen from a web page.

### Sending directly from OBS

No website, no virtual camera and no virtual audio cable; OBS can capture the sound of single applications
itself. Turn on *Allow sending directly from OBS* in the plugin settings, press *Save* and copy the address
shown there. In OBS: *Settings → Output → Output Mode: Advanced → Recording*:

| Setting | Value |
|---|---|
| Type | Custom Output (FFmpeg) |
| FFmpeg Output Type | Output to URL |
| File path or URL | the address from the plugin settings |
| Container Format | mpegts |
| Muxer Settings | `method=POST chunked_post=1 auth_type=basic` |
| Video Encoder | an **H.264** encoder (libx264, h264_qsv, h264_nvenc, h264_amf) |
| Keyframe interval | twice the frame rate (60 at 30 fps) |
| Audio Encoder | aac |

**Start Recording** starts the broadcast, **Stop Recording** ends it. OBS cannot record to a file at the same
time. The picture reaches the server unchanged: bitrate and quality are what you set in OBS, and the server's
processor is hardly used. The limits for resolution and frame rate in the plugin settings do not apply.

The address contains a secret key. Whoever has it can broadcast while the option is on, without a Jellyfin
account; *New key* replaces it. Over `http` it travels unencrypted, so use the `https` address outside your own
network. A reverse proxy must not buffer the request body (nginx: `proxy_request_buffering off;` and
`client_max_body_size 0;` for `/LiveCam/Obs`).

### Broadcasters who are not administrators

Select them under *Settings → Who may broadcast*. Jellyfin shows plugin pages to administrators only, so send
them the link `https://your-server/LiveCam/App` (with your base URL, if you use one; the settings page shows
the exact link). They must be signed in to Jellyfin in the same browser with "Remember me".

### Recording

Off by default. Turn on *Allow viewers to record broadcasts* in the settings. The normal record button then
works for users who have **Allow Live TV recording management** in their Jellyfin profile (the dashboard's
user settings). Press it again to stop; ending the broadcast stops it too. Files are written to
`livetv/recordings/<name and time>/` in Jellyfin's data folder (or your configured recording path), appear in
the *Recordings* library and stay until someone deletes them. One hour takes about 2.3 GB at 5 Mbit/s.
Recording stops when less than 2 GB of disk space is left. Recordings start at the moment the button is
pressed; series and scheduled recordings are not supported.

### OBS

Start OBS's **virtual camera** and select it as camera. It carries **no sound**: select your microphone, or
route OBS audio through a virtual audio cable (VB-CABLE on Windows, BlackHole on macOS, a PulseAudio/PipeWire
loopback on Linux). Leave noise suppression and echo cancellation off for music.

| Upload in Mbit/s | 30 fps | 60 fps | 120 fps |
|---|---|---|---|
| 480p | 2.2 | 3.2 | 4.6 |
| 720p (default) | 4.1 | 6.1 | 9.1 |
| 1080p | 6.8 | 10 | 15 |
| 1440p | 14 | 20 | 30 |
| 4K | 27 | 40 | 60 |

These are the automatic values. You can also set the video bitrate yourself (0.5 to 100 Mbit/s); the upload is
then about 20 % higher than that. The output is H.264 with AAC audio. AV1 cannot be carried in the MPEG-TS stream
Jellyfin reads from the plugin.

The camera decides what is possible: LiveCam never upscales, and the page shows what the camera delivers.
For OBS, set output resolution and FPS in *Settings → Video* before starting the virtual camera.

By default the plugin uses the first graphics card encoder that works (NVENC, then Quick Sync, then AMF) and
otherwise the CPU; the settings can force one of them. **Quick Sync has been tested on an Intel Arc A380 under Windows; NVENC and AMF have not been tested on real hardware.** 4K at
120 fps exceeds what most viewer devices can decode as H.264; Jellyfin then transcodes, which costs more
server power.

## Settings

*Dashboard → Plugins → LiveCam → Settings*: channel name, channel image, maximum resolution and frame rate, video encoder, idle timeout
(default 30 s) and additional users who may broadcast. The server enforces the permission.

## Broadcasting over http

The browser decides which pages may use camera, microphone and screen. LiveCam cannot switch that off, but you
can tell the broadcaster's browser to make an exception. Only do this in a network you trust: without HTTPS,
sign-in data and video travel unencrypted.

* **Firefox:** open `about:config` and set `media.devices.insecure.enabled` and
  `media.getusermedia.insecure.enabled` to `true`. This applies to all `http` pages.
* **Chrome / Edge:** open `chrome://flags/#unsafely-treat-insecure-origin-as-secure` (in Edge `edge://flags/…`),
  enter the address, for example `http://192.168.1.10:8096`, enable it and restart the browser.

The Firefox way is tested with the camera; the Chrome way and screen sharing over `http` are not.

## Behaviour and limits

* Several people can broadcast at once (3 by default, up to 6, see the settings). Each broadcast is a Live TV
  channel of its own, named after its title, or "LiveCam", "LiveCam 2" and so on. Every broadcast costs server
  power. Administrators can end any broadcast, others only their own.
* Delay from camera to viewer is about 5–7 seconds in Jellyfin Web. Other apps buffer differently.
  After a network interruption of the broadcaster, viewers stay behind by roughly its length.
* A short network loss is bridged automatically. After 30 s without data, or when more than 45 s of video
  wait in the browser, the broadcast ends.
* Stopping takes a few seconds while viewers' players close; then the channel disappears.
* The plugin keeps the last few seconds of the stream in memory only (8 to 160 MB, depending on quality) and writes no video
  to disk unless someone records. Jellyfin itself writes HLS segments for each viewer into its transcode folder and never deletes
  them for live streams; LiveCam deletes those of its own channel after 10 minutes, so a viewer cannot
  rewind further than that.
* Live TV appears in the menu as soon as the plugin is installed, also while nothing is broadcast.
* The server re-encodes the browser's video to H.264/AAC, about 0.3 (720p, calm picture) to 1.1 (1080p,
  busy picture, 30 fps) CPU cores on a 2.1 GHz Xeon with the CPU encoder.
* Jellyfin serves a running live stream under `/LiveTv/LiveStreamFiles/<random id>/` **without sign-in**;
  the id is the protection. Jellyfin writes it to its server log, so treat logs accordingly while live.

## How it works

The page records with `MediaRecorder` and sends numbered chunks by HTTP POST (Jellyfin does not let plugins
serve WebSockets). The plugin pipes them into ffmpeg and keeps the resulting MPEG-TS in a ring buffer that
Jellyfin reads through `ILiveTvService`. The channel is added to and removed from the library directly, so
your other tuners are not refreshed.

## Development

```bash
./build.sh                         # build and unit tests in the .NET SDK container
./e2e/setup.sh                     # throw-away Jellyfin with the plugin on port 8096
node e2e/tests.js                  # mandatory browser tests (needs Node, Playwright, Chromium)
node e2e/features.js                # recording, "I am live" message, /LiveCam/App
node e2e/tuner.js                  # existing M3U tuner and uninstall (fresh setup)
xvfb-run -a node e2e/soak.js 60    # long run with the broadcaster in a background tab (needs Google Chrome)
```

`e2e/proxy.js` tests HTTPS behind Caddy at the root and under `/jellyfin`; `e2e/cpu.js` and
`e2e/screenshots.js` measure CPU and capture the pages.

## License

GPL-3.0, like other Jellyfin plugins. See [LICENSE](LICENSE).
