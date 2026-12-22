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
