# Handoff

## Objective

Build a WPF download manager, Chrome extension, and native messaging host. Derive the parity inventory from the official JDownloader SVN source pinned at implementation start, preserve upstream licenses and notices, and keep unfinished capabilities clearly identified.

## Current source state

- The public `main` baseline is `add4b3d7411861a430ba717c782386e099321d8b`. A workflow correction is being prepared locally on `main`.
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
- `build-installer.bat /s /no-publish` completed with exit code `0` on `fecbbdae352213b40f38ea4ff37ea4c4efe4614d`. It created package version `1.0.219050381`, `Setup.exe`, and `RELEASES`; the public release tag was `1.0.20261210.26381087`. Publication was skipped as requested by the command.
- Run `48495232868` on `add4b3d7411861a430ba717c782386e099321d8b` built the Squirrel package, then failed in `Publish normal release`. The workflow accessed `$run.started_at` without deserializing the `gh api` JSON, producing an empty timestamp and a `DateTimeOffset.Parse` exception. No release was created. The local correction uses `gh api --jq .started_at` and checks that the value is present before parsing; a new remote run is pending.
- Restore reported three SharpCompress advisories and one DeltaCompressionDotNet framework compatibility warning. They remain unresolved.
- No normal release or installed package is available.

## Public content and remaining work

- The current tracked files were sanitized through the approved public exporter; the current-file scan found no findings. GitHub issues, comments, Discussions, and releases had no additional findings.
- One earlier public commit message remains in history. No history rewrite was performed. The public wiki feature is enabled, but its wiki repository has not been created.
- Complete the Squirrel package build, then continue the required WPF and Chrome runtime flows, ported JDownloader capabilities, all applicable cross-surface features, hosted documentation, portable documentation companion, PDF, wiki, evidence, and normal release.
- No tests, browser flows, runtime dialogs, installation, or documentation deployment were verified for this handoff.
