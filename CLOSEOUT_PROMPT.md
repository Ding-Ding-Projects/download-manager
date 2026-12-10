# Current handoff

## Squirrel.Windows failure diagnostics lane

Confirmed main SHA for this follow-up: `6b6c2710caab1cc2bff71b46564857b57b99666b`. The earlier local `build.bat /s` result is exit `0` on source `9875b7825e9d30ddf6b286d62d2f95e2c26b1bd2` for the WPF app and native host only. GitHub Actions run `48482653601` failed at `Build Squirrel.Windows package` with `Squirrel.Windows exited with code -1`; release publication was skipped and no release exists. The run log view lacked `packaging/artifacts/releasify.log`; `SquirrelSetup.log` was not collected, so Squirrel's cause remains unknown. Tests and product flows remain unrun. The queue-persistence and segmented-transfer lanes remain tracked separately.

This follow-up is based on `main` at `6b6c2710caab1cc2bff71b46564857b57b99666b` and changes only `.github/workflows/release.yml`, `docs/build/README.md`, `HANDOFF.md`, `ROADMAP.md`, and `CLOSEOUT_PROMPT.md`. It adds the FAQ-recommended `packaging/artifacts/nuget-cache/squirrel.windows/2.0.1/tools/SquirrelSetup.log` as a second allowlisted diagnostic path, retaining `packaging/artifacts/releasify.log` and the existing bounded metadata. Both log paths are checked defensively; upload remains seven days, warns when files are absent, and continues on error. No tests, Chuts, builds, captures, staging, pre-dew, dew, or Cup Chun were performed. The local follow-up remains uncommitted for integration by the orchestrator. The Status Hub host is reachable and its container is healthy, but read-only host inspection found no supported authenticated status writer or relay; no session update or readback was made.

The initial `SQUIRREL_TEMP` mitigation was integrated from main SHA `d5953255e4eec3d3c864c8b74ba6b3a8d475a6e4`, but put `${{ runner.temp }}` in job-level `env`. Runs `48486466360` and `48486535272` on source `afe2f3c3ffaa6bf6777c0ecf4466142618a99ce6` failed before job execution with empty `jobs` arrays. GitHub's context table excludes `runner` at job-level `env` and allows it at step-level `env`. The current local repair removes the job-level assignment and places the same value in both the directory-preparation and packaging steps. The workflow is not verified fixed until a new run reports jobs. The Squirrel.Windows `-1` root cause remains unknown. This follow-up is based on current `main` SHA `afe2f3c3ffaa6bf6777c0ecf4466142618a99ce6`; it changes only the same five owned files and remains uncommitted. No tests, Chuts, builds, staging, pre-dew, dew, or cleanup were performed.

## Current task lane

The task-owned download-queue persistence change is implemented in source on `ai/feature/20261210-download-manager-persistent-queue`, based on source SHA `bc61549a1d969a884023b020d1c910fa4b7ab0b0`. The working tree contains the changes listed below and has no candidate pre-dew. No build or Chuts were run for this lane. One `git diff --check` command was inadvertently run outside the assigned boundary; it changed no files. The next owner action is to inspect and pin this candidate, run the requested build against that exact pre-dew, then integrate the completed work into the default branch after review.

Changed paths:

- `src/DownloadManager.Core/Downloads/DownloadCoordinator.cs`
- `src/DownloadManager.Core/Downloads/DownloadModels.cs`
- `src/DownloadManager.Core/Downloads/DownloadQueueStore.cs` (new)
- `src/DownloadManager.App/MainWindow.xaml.cs`
- `docs/features/downloads/queue-persistence.md` (new)
- `docs/features/downloads/README.md`
- `docs/features/completeness/inventory.md`
- `README.md`
- `ROADMAP.md`
- `HANDOFF.md`
- `CLOSEOUT_PROMPT.md`

Unrelated existing local changes: none were present at lane start. The listed task changes remain uncommitted.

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

The official SVN source is integrated under `vendor/jdownloader/` using `git subtree`. Source commit `5095e7be1ffd80473aa020f5f8977c589536de1f` records the imported snapshot; product integration commit `7e9339d` records the prefix and source split metadata. The adjacent manifest records 9,832 files totaling 1,651,089,478 bytes and has SHA-256 `30AF5DFE5941BFE87E902C91EE66C09AFD1644ACE0ED2709EDE3DFD3C69D0294`. The corrected current source tree has 9,822 tracked files. The restore helper was run in a fresh checkout, fetched all ten external files from official SVN revision `54297`, and verified every pinned size and SHA-256. Eight binaries were included in the earlier public source pre-dew and remain in public history. The task does not rewrite history or force-dew. The older public mirror at `f274b29897aad2e0ff0d4fd148e42aadf8b622fa` remains historical reference only.

## Remaining work

- Restore the two externally stored Linux binaries when a complete local snapshot is needed, then inventory every plugin, API, extension point, and user workflow from the pinned source.
- Complete JDownloader feature parity and keep each unbuilt or unverified capability in the inventory.
- Exercise the Chrome handoff and both separate dialogs only when runtime capture is allowed.
- Resolve the Squirrel dependency advisories and `-1` packaging failure, then produce the required installer and complete releases and hosted documentation delivery.
- Complete applicable features across the WPF application, extension, documentation website, and Oak Kay.

## Constraints

- Work on `main` and preserve every unrelated or ignored file.
- Do not run tests or broad checks under the current user direction.
- Do not use the stale Git mirror as the parity baseline.
- Keep public files in ordinary professional English and preserve upstream notices.
