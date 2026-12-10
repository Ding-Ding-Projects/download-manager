# Handoff

## Objective

Build a WPF download manager, Chrome extension, and native messaging host. Derive the parity inventory from the official JDownloader SVN source pinned at implementation start, preserve upstream licenses and notices, and keep unfinished capabilities clearly identified.

## Current source state

- Anotepad and Paste2Org hoster behavior have partial implementations. The Anotepad handler compiled on source `712230cda61a30d1f9bc5e84e6cd5254a98113e6`; Paste2Org compiled and packaged locally on source `4357009` with `/no-publish`. Runtime behavior remains unverified.
- Source implementations include the WPF queue and category paths, separate always-on-top start and progress windows, Brother Mode controls, Chrome MV3 capture, the native messaging host, queue persistence, segmented transfers, bounded transient retries, a hoster response registry, and public Anotepad and Paste2Org text extraction.
- These source changes do not prove the required built user flows. The no-test/no-check direction remains in effect.

## Interface redesign, 2026-12-10

- The WPF app was rebuilt in the Signal glass look: shared theme `src/DownloadManager.App/Theme/SignalGlass.xaml`, frameless windows (`Theme/WindowFrame.cs`), a moving background (`Theme/AuroraBackground.cs`), a central motion switch (`Theme/Motion.cs`) that respects the Windows animation setting, a Ctrl+Shift+F command palette with a regular-expression toggle, accent and motion settings, non-blocking toasts, per-chunk progress, and Brother Mode durations from seconds to years.
- The documentation website in `site/` uses the same tokens, defaults to dark, and gained page, card, meter and background motion. Its Canvas page lists the design boards.
- Design boards for every surface are in `design/` (see `design/README.md`).
- Not verified: no Windows build was run for this change and no screenshots of the built app exist. The release workflow on push is the first compile check. The Chrome extension was not restyled.

## JDownloader source and parity

- The official SVN snapshot is integrated under `vendor/jdownloader/`, using JDownloader, JDBrowser, and MyJDownloaderClient revision `54297` plus AppWorkUtils revision `4857`.
- The plugin inventory lists 1,792 annotated hoster and decrypter classes. DirectHTTP, AnotepadCom, and Paste2Org are partial ports; 1,789 plugin classes remain unported. The local installer build on `4357009` exited `0` and created a Squirrel package using `/no-publish`; Paste2Org runtime behavior is unverified.
- The import records 9,832 files. Ten large tool binaries are held in an external source manifest and restore helper. Eight binaries from the initial source commit remain in public history.
- The older GitHub mirror revision `f274b29897aad2e0ff0d4fd148e42aadf8b622fa` is historical reference only.

## Build and installer

- `build.bat /s` completed locally with exit code `0` on source `dc2f8ec1b488dbba6e3100173bbcb62096ca9a01`. The WPF application and native host were published; no runtime flow was exercised.
- Run `48493415709` on source `4280b491a979ca44ab85d78c25cf3abfb2616702` reached Squirrel packaging and failed with exit code `-1`. Diagnostic collection and upload succeeded. Normal release publication was skipped.
- `build-installer.bat /s /no-publish` completed with exit code `0` on `fecbbdae352213b40f38ea4ff37ea4c4efe4614d`. It created package version `1.0.219050381`, `Setup.exe`, and `RELEASES`; the public release tag was `1.0.20261210.26381087`. Publication was skipped as requested by the command.
- `build-installer.bat /s /no-publish` completed with exit code `0` on `712230cda61a30d1f9bc5e84e6cd5254a98113e6`. It created package version `1.0.219053096`, `Setup.exe`, and `RELEASES`; publication was skipped.
- Runs `48495232868` and `48496101925` built the Squirrel package, then failed in `Publish normal release` because the workflow queried the absent `started_at` field. Run `48496642204` succeeded after the workflow switched to `run_started_at`.
- Normal release `v1.0.22.1` was published from source `af713ea19bfc68f091c68adfd4f0c38d45461dfd`. Readback confirmed the release is neither draft nor prerelease and contains `Setup.exe`, `RELEASES`, and `DownloadManager-1.0.22-full.nupkg`.
- Restore reported three SharpCompress advisories and one DeltaCompressionDotNet framework compatibility warning. They remain unresolved.
- No matching local installation was present, so no installation update was performed. The released package is available; installation lifecycle behavior remains unverified.

## Public content and remaining work

- The current tracked files were sanitized through the approved public exporter; the current-file scan found no findings. GitHub issues, comments, Discussions, and releases had no additional findings.
- One earlier public commit message remains in history. No history rewrite was performed. The public wiki feature is enabled, but its wiki repository has not been created.
- Continue the required WPF and Chrome runtime flows, ported JDownloader capabilities, all applicable cross-surface features, hosted documentation, portable documentation companion, PDF, wiki, evidence, and installation lifecycle.
- No tests, browser flows, runtime dialogs, installation, or documentation deployment were verified for this handoff.
