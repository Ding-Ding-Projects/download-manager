# Current handoff

## Objective and direction

Continue the public WPF download manager and Chrome extension on `main`. Use the official JDownloader SVN snapshot pinned at implementation start as the parity baseline. Preserve upstream notices and licenses. The user requested implementation and builds without tests or broad checks; skipped runtime and feature evidence remains incomplete.

## Current baseline

- Public `main`: `4fd98982765d68644e081ca4a7e3e3ccfe9124a3`.
- The current main source includes the queue, category paths, separate always-on-top dialogs, Chrome capture, native messaging, queue persistence, segmented transfers, retry handling, and the source-derived plugin inventory. A partial Anotepad note plugin is being added.
- The plugin inventory contains 1,792 hoster and decrypter classes. DirectHTTP and AnotepadCom are partial; 1,790 classes remain unported. Full JDownloader parity remains incomplete.

## Current delivery state

- `build.bat /s` completed with exit code `0` on `dc2f8ec1b488dbba6e3100173bbcb62096ca9a01`, publishing the WPF app and native host. This is not runtime evidence.
- Runs `48495232868` and `48496101925` built the Squirrel package, then failed at `Publish normal release` because the workflow requested the absent `started_at` field. Run `48496642204` succeeded after the workflow switched to `run_started_at`.
- Normal release `v1.0.21.1` targets `4fd98982765d68644e081ca4a7e3e3ccfe9124a3`, is neither draft nor prerelease, and includes `Setup.exe`, `RELEASES`, and `DownloadManager-1.0.21-full.nupkg`.
- No matching local installation was found, so no installation update was performed. The installation lifecycle remains unverified.
- The documentation homepage is `https://ding-ding-projects.github.io/download-manager/`. The configured address was read back, but the latest content deployment is unverified; no active documentation workflow appears in the workflow list.
- The current tracked-file scan found no public-language findings. One earlier public commit message remains in history, and no history rewrite has been performed. No additional findings were present in issues, comments, Discussions, or releases. The wiki feature is enabled but the wiki repository is not initialized.

## Next actions

1. Continue the required WPF, Chrome capture, native host, and per-download dialog implementation; runtime acceptance remains unavailable under the no-test/no-check direction.
2. Port the inventoried JDownloader capabilities and plugins, keeping each unfinished item visible.
3. Complete the applicable feature inventory, hosted documentation, portable companion, PDF, wiki, and current built-surface evidence.
4. Verify installation and update behavior only when a matching local installation exists.
