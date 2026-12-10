# Handoff

## Current task

Implement a Windows download manager, a Chrome extension, and a local native messaging bridge, then derive a complete capability map from the current official JDownloader source. The active request prioritizes changes landing on `main`, direct implementation and builds, no test or broad-check runs, and frequent integration to `main`.

## Current evidence

- Confirmed default-branch baseline for this follow-up: `main` at `6b6c2710caab1cc2bff71b46564857b57b99666b`. The earlier `build.bat /s` completed locally with exit code `0` on source `9875b7825e9d30ddf6b286d62d2f95e2c26b1bd2` for the WPF application and native host; this does not prove installer or runtime behavior.
- GitHub Actions run `48482653601` on that source failed at `Build Squirrel.Windows package` with `Squirrel.Windows exited with code -1`. The normal release step was skipped and no release was produced. The run log view did not contain `packaging/artifacts/releasify.log`; the underlying Squirrel.Windows reason remains unknown.
- Two implementation lanes remain tracked from the earlier baseline: `ai/feature/20261210-download-manager-persistent-queue` and `ai/feature/20261210-download-manager-segmented-transfers`. Their changes are not part of this diagnostic lane's edits.
- Status Hub update remains pending: SSH reached the inventoried host, and the `agent-status-hub` container reported healthy, but read-only host inspection found no supported authenticated status writer or relay. No session update or readback was made.
- The release workflow now has failure-only diagnostic collection and upload steps for the Squirrel.Windows package step. The allowlisted outputs are `packaging/artifacts/releasify.log`, `packaging/artifacts/nuget-cache/squirrel.windows/2.0.1/tools/SquirrelSetup.log`, and a metadata file containing only the run ID, exact `GITHUB_SHA`, job outcome, runner name/OS/architecture, and UTC collection timestamp. Upload retention is seven days, missing files warn, and both steps continue on error so release validation remains unchanged. The Squirrel.Windows FAQ identifies `SquirrelSetup.log` as the `--releasify` diagnostic file.
- The latest failed run remains `48482653601` on source `9875b7825e9d30ddf6b286d62d2f95e2c26b1bd2`, step `Build Squirrel.Windows package`, output `Squirrel.Windows exited with code -1`. The run log view did not contain `packaging/artifacts/releasify.log`; the root cause is unknown. No new build or tests were run for this workflow change.
- The FAQ-path follow-up is source-bound to `main` at `6b6c2710caab1cc2bff71b46564857b57b99666b`; the new collection path has not run in GitHub Actions. No gates or builds were run for this update.
- The initial `SQUIRREL_TEMP` attempt was based on `main` at `d5953255e4eec3d3c864c8b74ba6b3a8d475a6e4` and placed `${{ runner.temp }}` in job-level `env`. GitHub run `48486466360` and run `48486535272`, both on `afe2f3c3ffaa6bf6777c0ecf4466142618a99ce6`, failed before job execution with `jobs: []`. GitHub's context availability table excludes `runner` from job-level `env` and allows it in step-level `env`. The current local repair removes the job-level assignment and sets the same `SQUIRREL_TEMP` value in the preparation and packaging step `env` blocks. The existing failure run's Squirrel.Windows `-1` root cause remains unknown. The workflow is not verified as fixed until a later run reports jobs. No gates or builds were run.

- The project uses the default `main` branch.
- The WPF queue, category paths, separate always-on-top start and progress windows, Brother Mode controls, Chrome extension, native messaging host, and task-oriented documentation source are present.
- `build.bat /s` completed with exit code `0`, publishing the WPF application and native messaging host. This is source-build evidence only.
- The latest `build-installer.bat /s /no-publish` run rebuilt and packed the application, then Squirrel.Windows exited with code `-1`; no `Setup.exe` or `RELEASES` was produced, and the captured Squirrel output was empty.
- The official SVN source is integrated under `vendor/jdownloader/` using `git subtree`. Source commit `5095e7be1ffd80473aa020f5f8977c589536de1f` records the imported snapshot; product integration commit `7e9339d` records the prefix and source split metadata. The adjacent manifest records 9,832 files totaling 1,651,089,478 bytes and SHA-256 `30AF5DFE5941BFE87E902C91EE66C09AFD1644ACE0ED2709EDE3DFD3C69D0294`.
- The corrected current source tree has 9,822 tracked files. Ten large tool binaries are listed in `vendor/jdownloader-svn-r54297-external-assets.json`. The restore helper was exercised in a fresh checkout, fetched all ten from official SVN revision `54297`, and verified each pinned size and SHA-256. Eight binaries from the first source commit remain in public history. No history rewrite or force-push was attempted.
- The older public mirror revision `f274b29897aad2e0ff0d4fd148e42aadf8b622fa`, dated 2024-09-27, is historical reference only.
- No product release, installer build, browser interaction, runtime dialog flow, or deployed documentation website has been verified.
- The current task lane adds source for atomic download-queue persistence, startup restoration, progress-window reconnection, and validated partial-file range resumption. No build or runtime recovery was run for this change; its candidate remains uncommitted for integration review.
- No tests or lint were run, per the current request. Required runtime and visual evidence remain unavailable under the no-checking direction.

## Remaining work

See [ROADMAP.md](ROADMAP.md) and the [feature inventory](docs/features/completeness/inventory.md). The feature rows remain incomplete or unverified at this documentation snapshot. The dialog and extension source paths exist, but their acceptance flows have not been exercised in the built application.

## Next actions

1. Build and exercise saved queue restoration, shutdown recovery, paused/canceled state handling, and partial range resumption from the current task candidate; keep this slice incomplete until those results are reviewed.
2. Continue the WPF queue, category routing, download engine, and per-transfer controls; preserve the completed start and progress window source.
3. Connect and package the Chrome extension with the native host registration, then exercise capture, acceptance, Cancel, and individual progress windows when runtime capture is permitted.
4. Use the verified source-asset restore helper for a complete local copy; keep all ten restored files out of the current tracked tree and regular future pushes.
5. Inventory all supported capabilities against the official source, without using the historical mirror as a baseline.
6. Resolve the Squirrel toolchain restore advisories and the `-1` packaging failure, then build the installer through `build-installer.bat`.
7. Complete and deploy the documentation website, PDF, portable companion, release, and every applicable cross-surface feature before claiming delivery.
