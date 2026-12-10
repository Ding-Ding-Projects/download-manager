# Current handoff

## Objective and direction

Continue the public WPF download manager and Chrome extension on `main`. Use the official JDownloader SVN snapshot pinned at implementation start as the parity baseline. Preserve upstream notices and licenses. The user requested implementation and builds without tests or broad checks; skipped runtime and feature evidence remains incomplete.

## Current baseline

- Public `main`: `4280b491a979ca44ab85d78c25cf3abfb2616702`.
- The package-version change is committed locally on `main` at `fecbbdae352213b40f38ea4ff37ea4c4efe4614d`; it is not yet pushed to public `main`.
- The current main source includes the queue, category paths, separate always-on-top dialogs, Chrome capture, native messaging, queue persistence, segmented transfers, retry handling, and the source-derived plugin inventory.
- The plugin inventory contains 1,792 hoster and decrypter classes, all marked not ported. Full JDownloader parity remains incomplete.

## Current delivery state

- `build.bat /s` completed with exit code `0` on `dc2f8ec1b488dbba6e3100173bbcb62096ca9a01`, publishing the WPF app and native host. This is not runtime evidence.
- Run `48495232868` on `add4b3d7411861a430ba717c782386e099321d8b` built the Squirrel package, then failed at `Publish normal release`: the workflow read `started_at` from raw JSON text, leaving an empty value for `DateTimeOffset.Parse`. No release was created.
- The local workflow correction retrieves `.started_at` with `gh api --jq` and rejects an empty response before parsing. It is not yet committed or remotely verified.
- `build-installer.bat /s /no-publish` completed with exit code `0` on `fecbbdae352213b40f38ea4ff37ea4c4efe4614d`. Squirrel created package version `1.0.219050381`, `Setup.exe`, and `RELEASES`; publication was skipped. A new remote run and normal release remain pending.
- The documentation homepage is `https://ding-ding-projects.github.io/download-manager/`. The latest source correction is not yet deployed.
- The current tracked-file scan found no public-language findings. One earlier public commit message remains in history, and no history rewrite has been performed. No additional findings were present in issues, comments, Discussions, or releases. The wiki feature is enabled but the wiki repository is not initialized.

## Next actions

1. Commit the package-version correction and its documentation on `main`.
2. Run `build-installer.bat /s /no-publish`; report its exact result without running tests.
3. If Squirrel succeeds, preserve the source-bound build result, then publish only through the normal release path and verify it separately.
4. Continue the required WPF, Chrome capture, native host, and per-download dialog implementation and runtime acceptance when permitted.
5. Port the inventoried JDownloader capabilities and plugins, keeping each unfinished item visible.
6. Complete the applicable feature inventory, documentation delivery formats, wiki, evidence, and normal release before claiming completion.
