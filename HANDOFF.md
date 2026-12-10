# Handoff

## Current task

Implement a Windows download manager, a Chrome extension, and a local native messaging bridge, then derive a complete capability map from the current official JDownloader source. The active request prioritizes changes landing on `main`, direct implementation and builds, no test or broad-check runs, and frequent integration to `main`.

## Current evidence

- The project uses the default `main` branch.
- The WPF queue, category paths, separate always-on-top start and progress windows, Brother Mode controls, Chrome extension, native messaging host, and task-oriented documentation source are present.
- `build.bat /s` completed with exit code `0`, publishing the WPF application and native messaging host. This is source-build evidence only.
- Official SVN reports revision `54297` for JDownloader, JDBrowser, and MyJDownloaderClient, and AppWorkUtils revision `4857`. JDBrowser and MyJDownloaderClient were retrieved. JDownloader and AppWorkUtils transfers remain partial, so the source inventory and plugin counts are not complete.
- The older public mirror revision `f274b29897aad2e0ff0d4fd148e42aadf8b622fa`, dated 2024-09-27, is historical reference only.
- No product release, installer build, browser interaction, runtime dialog flow, or deployed documentation website has been verified.
- No tests or lint were run, per the current request. Required runtime and visual evidence remain unavailable under the no-checking direction.

## Remaining work

See [ROADMAP.md](ROADMAP.md) and the [feature inventory](docs/features/completeness/inventory.md). The feature rows remain incomplete or unverified at this documentation snapshot. The dialog and extension source paths exist, but their acceptance flows have not been exercised in the built application.

## Next actions

1. Continue the WPF queue, category routing, download engine, and per-transfer controls; preserve the completed start and progress window source.
2. Connect and package the Chrome extension with the native host registration, then exercise capture, acceptance, Cancel, and individual progress windows when runtime capture is permitted.
3. Complete the official SVN transfer at revisions `54297` and `4857`, preserve upstream notices and licenses, and inventory all supported capabilities without using the historical mirror as a baseline.
4. Resolve the Squirrel toolchain restore advisories, then build the installer through `build-installer.bat` when packaging work resumes.
5. Complete and deploy the documentation website, PDF, portable companion, release, and every applicable cross-surface feature before claiming delivery.
