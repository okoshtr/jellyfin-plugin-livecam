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
