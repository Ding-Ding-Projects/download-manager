# Handoff

## Objective

Build a WPF download manager, Chrome extension, and native messaging host. Derive the parity inventory from the official JDownloader SVN source pinned at implementation start, preserve upstream licenses and notices, and keep unfinished capabilities clearly identified.

## Current source state

- The current public `main` baseline is `4280b491a979ca44ab85d78c25cf3abfb2616702`. Packaging and handoff updates are being prepared on `main`.
- Source implementations include the WPF queue and category paths, separate always-on-top start and progress windows, Brother Mode controls, Chrome MV3 capture, the native messaging host, queue persistence, segmented transfers, and bounded transient retries.
- These source changes do not prove the required built user flows. The no-test/no-check direction remains in effect.

## JDownloader source and parity

- The official SVN snapshot is integrated under `vendor/jdownloader/`, using JDownloader, JDBrowser, and MyJDownloaderClient revision `54297` plus AppWorkUtils revision `4857`.
- The plugin inventory lists 1,792 annotated hoster and decrypter classes. Every listed class remains not ported; source parity is incomplete.
- The import records 9,832 files. Ten large tool binaries are held in an external source manifest and restore helper. Eight binaries from the initial source commit remain in public history.
- The older GitHub mirror revision `f274b29897aad2e0ff0d4fd148e42aadf8b622fa` is historical reference only.

## Build and installer

- `build.bat /s` completed locally with exit code `0` on source `dc2f8ec1b488dbba6e3100173bbcb62096ca9a01`. The WPF application and native host were published; no runtime flow was exercised.
- Run `48493415709` on source `4280b491a979ca44ab85d78c25cf3abfb2616702` reached Squirrel packaging and failed with exit code `-1`. Diagnostic collection and upload succeeded. Normal release publication was skipped.
- The current source change gives Squirrel a three-part numeric package version and keeps the public release tag separate. Its installer-build result is pending.
- No normal release or installed package is available.

## Public content and remaining work

- The current tracked files were sanitized through the approved public exporter; the current-file scan found no findings. GitHub issues, comments, Discussions, and releases had no additional findings.
- One earlier public commit message remains in history. No history rewrite was performed. The public wiki feature is enabled, but its wiki repository has not been created.
- Complete the Squirrel package build, then continue the required WPF and Chrome runtime flows, ported JDownloader capabilities, all applicable cross-surface features, hosted documentation, portable documentation companion, PDF, wiki, evidence, and normal release.
- No tests, browser flows, runtime dialogs, installation, or documentation deployment were verified for this handoff.
