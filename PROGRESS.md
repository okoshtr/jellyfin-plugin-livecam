# Progress

Target: Jellyfin 12.4 (NuGet 12.4.0, image `jellyfin/jellyfin:12.4`), net10.0.
Work goes straight to `main` (owner's instruction for this new repository). No releases/tags without consent.

## Done
- Feasibility spike (2026-12-22): browser -> plugin -> Live TV channel -> Jellyfin Web. Channel visible ~3 s,
  picture ~10 s after the viewer presses play, glass-to-glass latency ~6 s.
- Plugin core, broadcast page, settings page.

## Next
- Unit tests, mandatory E2E cases, screenshots, soak test, packaging, README.

## Decisions
- In-memory MPEG-TS ring buffer instead of a growing file: no temp files, bounded memory.
- Channel/programme are written directly with ILibraryManager (no full guide refresh). Item ids mirror
  `LiveTvDtoService` so a later guide refresh finds the same items.
- Jellyfin probes the stream itself: self-declared streams get flagged interlaced for plugin services.
- On stop, viewers' playback is stopped before the channel is removed.
- Non-admin broadcasters can be allowed in settings (enforced server side), but get no page before V2.

## Build and test
- `./build.sh` (needs Docker). E2E: `e2e/setup.sh`, then `node e2e/<test>.js`.

## 0.2.0 (resolution up to 4K, frame rate up to 120 fps, hardware encoders)

* User confirmed 0.1.0 works on their Windows server.
* 60 min soak (0.1.0 code): PASS, 720p, memory/CPU/disk stable. Latency 5.5-5.7 s, then 9.4 s from minute 47 on
  (viewer stayed behind, probably because builds ran in parallel; not verified).
* 0.2.0: 24 unit tests, tests.js (14 cases; viewer 16 s behind after the 10 s outage in this run), tuner.js PASS.
  quality.js PASS: 720p60, 720p120, 1080p60, 1440p30, 2160p30 with CPU encoder on 4 cores (latency 6.3 s, 4K 11.6 s).
* Not tested: NVENC/QSV/AMF on real hardware (only the CPU fallback), 4K60/4K120.
* Open: README/packaging done; catalog install and ZIP-in-fresh-container test, recording check by API, final report.

## 0.4.0 (recording, go-live message, /LiveCam/App)

* 0.3.0 added a selectable video bitrate.
* Recording: Jellyfin's built-in recorder looks channels up under its own service name, so the plugin records
  itself (ring buffer -> .ts in the recordings folder, one folder per recording, locked NFO so the title is not
  sent to online databases). Off by default; needs the user's "Live TV recording management" permission.
* Non-administrators broadcast from /LiveCam/App (static page, uses the web client's sign-in).
* Test results: 30 unit tests; tests.js 14/14 (viewer ~16 s behind 20 s after a 10 s outage), tuner.js, quality.js,
  features.js (6/6) PASS; install from a local plugin repository PASS.
* Not tested: hardware encoders on real hardware, 4K60/4K120, /LiveCam/App on real phones, recording on Windows.
* Open for release day (needs the owner's consent): make repository public, push tag v0.4.0.0 (release workflow
  never ran yet).
* Not implemented: streaming directly from OBS.

## 0.4.1

* Firefox recorded nothing when an audio codec was named and the stream had no audio track; codecs now follow the
  tracks, and a broadcast without any recorded data ends after 10 s with a message.
* A microphone that failed to open was stored as "no microphone"; now only an explicit choice is stored, and the
  failure is shown.
* Tested in Firefox 1.63 (Playwright): with microphone (viewer plays), without microphone. tests.js and
  features.js PASS in Chromium.
* 0.4.2: link from the broadcast page to the settings. Quick Sync confirmed by the owner on an Arc A380 (Windows).

## 0.5.0

* Screen or window as source (Chromium and Firefox, with a viewer check). A still screen delivered no frames and
  ended the broadcast, so the screen is redrawn at a steady rate. Not tested: real Windows screen and system
  sound, a screen broadcast with the tab in the background.
* Encoder "automatic" is the default; only the CPU fallback is tested here (no graphics card).
* Screenshots in the README. 36 unit tests, tests.js and features.js PASS.
* Direct input from OBS (`/LiveCam/Obs`, off by default, secret key as basic auth). Tested with OBS 30 on Linux:
  start, stop in OBS, admin stop, viewer picture, second sender, wrong key, HEVC rejected, key not in logs.
  Not tested: OBS on Windows, hardware encoders in OBS, behind a reverse proxy, recording of an OBS broadcast.

## 0.6.0

* Several broadcasts at once (default 3, max 6), one channel each, named after the title; recordings per channel.
  Tested: two browser senders, viewer picture on both, viewer counts, two recordings, full house, admin stop.
* The page no longer requires a secure context if the browser hands out the camera anyway (Firefox prefs, tested).
* 37 unit tests, tests.js, features.js and the OBS error cases PASS. Not tested: several 1440p/4K broadcasts at once
  (server load), OBS and browser senders at the same time.
