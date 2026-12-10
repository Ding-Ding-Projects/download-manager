# Current handoff

## Objective

Build a WPF download manager, Chrome download-capture extension, and native messaging host. Derive complete feature parity from the pinned official JDownloader SVN source, preserve source notices and licenses, and keep unfinished work explicit.

## Implemented in source

- WPF queue shell and category-based default destinations.
- Separate always-on-top Start Download window with editable destination, Download later scheduling, and Cancel before queue insertion.
- A separate always-on-top progress window per accepted transfer, with pause, resume, cancel, progress, byte counts, rate, estimated remaining time when known, and failure/completion state.
- Brother Mode settings for grace timing, speed schedules, an initial byte budget, deferred continuation, and a small-file exemption.
- Chrome extension source that pauses new browser downloads and sends capture metadata to the native messaging host.
- Native messaging host source and same-user named-pipe bridge.
- Per-surface feature inventory and task-oriented documentation source.

## Build evidence

`build.bat /s` completed with exit code `0` on 2026-12-10 and published the WPF application and native host. This is build evidence only. Tests, browser interaction, runtime dialog flows, installer behavior, and deployment were not verified.

The latest `build-installer.bat /s /no-publish` rebuilt and packed the application, but Squirrel.Windows exited with code `-1`. It produced no `Setup.exe` or `RELEASES`; the captured output file was empty. The Squirrel invocation and package target edits remain unverified.

## Source baseline

The complete official SVN snapshot is available locally at JDownloader, JDBrowser, and MyJDownloaderClient revision `54297`, plus AppWorkUtils revision `4857`. Its manifest records 9,832 files totaling 1,651,089,478 bytes and has SHA-256 `30AF5DFE5941BFE87E902C91EE66C09AFD1644ACE0ED2709EDE3DFD3C69D0294`. The source is not yet integrated into this Oak Kay. Two Linux tool binaries exceed GitHub's 100 MiB regular-file limit and need the supported cloud-asset route. The older public mirror at `f274b29897aad2e0ff0d4fd148e42aadf8b622fa` remains historical reference only.

## Remaining work

- Add the pinned SVN snapshot under `vendor/jdownloader/` with `git subtree`, preserve upstream licenses and notices, and provide a source-bound restoration path for the two oversized binaries.
- Inventory every plugin, API, extension point, and user workflow from the pinned source.
- Complete JDownloader feature parity and keep each unbuilt or unverified capability in the inventory.
- Exercise the Chrome handoff and both separate dialogs only when runtime capture is allowed.
- Resolve the Squirrel dependency advisories and `-1` packaging failure, then produce the required installer and complete releases and hosted documentation delivery.
- Complete applicable features across the WPF application, extension, documentation website, and Oak Kay.

## Constraints

- Work on `main` and preserve every unrelated or ignored file.
- Do not run tests or broad checks under the current user direction.
- Do not use the stale Git mirror as the parity baseline.
- Keep public files in ordinary professional English and preserve upstream notices.
