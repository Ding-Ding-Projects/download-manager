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

## Source baseline

Official SVN revisions are pinned at JDownloader, JDBrowser, and MyJDownloaderClient `54297`, and AppWorkUtils `4857`. JDBrowser and MyJDownloaderClient were retrieved. JDownloader and AppWorkUtils remain partial. The older public mirror at `f274b29897aad2e0ff0d4fd148e42aadf8b622fa` is historical reference only.

## Remaining work

- Finish the pinned official SVN source transfer and inventory every plugin, API, extension point, and user workflow.
- Add the complete source as a dedicated source subtree after preserving all upstream licenses and notices.
- Complete JDownloader feature parity and keep each unbuilt or unverified capability in the inventory.
- Exercise the Chrome handoff and both separate dialogs only when runtime capture is allowed.
- Resolve the Squirrel dependency advisories, build the installer, and complete releases and hosted documentation delivery.
- Complete applicable features across the WPF application, extension, documentation website, and Oak Kay.

## Constraints

- Work on `main` and preserve every unrelated or ignored file.
- Do not run tests or broad checks under the current user direction.
- Do not use the stale Git mirror as the parity baseline.
- Keep public files in ordinary professional English and preserve upstream notices.
