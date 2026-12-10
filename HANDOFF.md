# Handoff

## Current task

Implement a Windows download manager, a Chrome extension, and a local native messaging bridge, then derive a complete capability map from the current official JDownloader source. The active request prioritizes changes landing on `main`, direct implementation and builds, no test or broad-check runs, and frequent integration to `main`.

## Current evidence

- The project uses the default `main` branch.
- The WPF queue, category paths, separate always-on-top start and progress windows, Brother Mode controls, Chrome extension, native messaging host, and task-oriented documentation source are present.
- `build.bat /s` completed with exit code `0`, publishing the WPF application and native messaging host. This is source-build evidence only.
- The latest `build-installer.bat /s /no-publish` run rebuilt and packed the application, then Squirrel.Windows exited with code `-1`; no `Setup.exe` or `RELEASES` was produced, and the captured Squirrel output was empty.
- The official SVN source is integrated under `vendor/jdownloader/` using `git subtree`. Source commit `5095e7be1ffd80473aa020f5f8977c589536de1f` records the imported snapshot; product integration commit `7e9339d` records the prefix and source split metadata. The adjacent manifest records 9,832 files totaling 1,651,089,478 bytes and SHA-256 `30AF5DFE5941BFE87E902C91EE66C09AFD1644ACE0ED2709EDE3DFD3C69D0294`.
- The corrected current source tree has 9,822 tracked files. Ten large tool binaries are listed in `vendor/jdownloader-svn-r54297-external-assets.json`; the restore helper was run against the local source copies and confirmed every pinned size and SHA-256 without downloading or changing a file. Its missing-file SVN export path remains unverified. Eight binaries from the first source pre-dew remain in public history. No history rewrite or force-dew was attempted.
- The older public mirror revision `f274b29897aad2e0ff0d4fd148e42aadf8b622fa`, dated 2024-09-27, is historical reference only.
- No product release, installer build, browser interaction, runtime dialog flow, or deployed documentation website has been verified.
- No tests or lint were run, per the current request. Required runtime and visual evidence remain unavailable under the no-checking direction.

## Remaining work

See [ROADMAP.md](ROADMAP.md) and the [feature inventory](docs/features/completeness/inventory.md). The feature rows remain incomplete or unverified at this documentation snapshot. The dialog and extension source paths exist, but their acceptance flows have not been exercised in the built application.

## Next actions

1. Continue the WPF queue, category routing, download engine, and per-transfer controls; preserve the completed start and progress window source.
2. Connect and package the Chrome extension with the native host registration, then exercise capture, acceptance, Cancel, and individual progress windows when runtime capture is permitted.
3. Run the source-asset restore helper when a complete local copy is needed; keep all ten restored files out of the current source tree and regular future dews.
4. Inventory all supported capabilities against the official source, without using the historical mirror as a baseline.
5. Resolve the Squirrel toolchain restore advisories and the `-1` packaging failure, then build the installer through `build-installer.bat`.
6. Complete and deploy the documentation website, PDF, portable companion, release, and every applicable cross-surface feature before claiming delivery.
