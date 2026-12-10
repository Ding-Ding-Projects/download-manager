# Roadmap

This checklist reports work state, not product promises. A visible feature stays unchecked until its implementation is complete and its required built-surface evidence exists. The owner currently requested direct implementation and builds without test or broad-check runs; skipped evidence remains unverified.

## Source baseline

- [x] Import the official SVN source snapshot pinned at JDownloader, JDBrowser, and MyJDownloaderClient revision `54297`, plus AppWorkUtils revision `4857`. The source prefix contains 9,822 tracked files and the adjacent manifest records all 9,832. The restore helper fetched all ten external tool binaries from official SVN in a fresh checkout and verified their pinned sizes and SHA-256 values. Eight binary blobs from the initial source pre-dew remain in public history; no history rewrite was performed.
- [ ] Inventory every official source capability, hoster plugin, decrypter plugin, extension, API, and supported workflow against the pinned snapshot.
- [ ] Build the source-derived parity map and preserve applicable upstream license and notice files for every copied or modified file.

## WPF application

- [ ] Deliver the productive download queue and category workspace.
- [ ] Deliver the always-on-top Start Download dialog with source, filename, category, category-derived default destination, editable path, Download, Download later, and Cancel.
- [ ] Keep Cancel side-effect free for the manager queue.
- [ ] Deliver one separate always-on-top progress window for each accepted transfer, with truthful transfer details and pause, resume, cancel, error, and completion actions.
- [ ] Verify persistent queue restoration, truthful saved states, atomic queue updates, and validated partial-file resumption in the built application. Source implementation is present; build and runtime recovery evidence are pending.
- [ ] Deliver Brother Mode timing, speed schedules, initial transfer budget, deferred remainder, and small-file exemption.
- [ ] Deliver every applicable feature in the [cross-surface feature inventory](docs/features/completeness/inventory.md).

## Chrome and local bridge

- [ ] Deliver early Chrome download capture and a native messaging handoff.
- [ ] Confirm the manager dialog appears before the manager starts a transfer.
- [ ] Confirm acceptance enqueues the same source and destination and Cancel leaves the manager queue unchanged.
- [ ] Deliver a useful extension popup, active-tab handoff, permissions explanation, and reconnect behavior.

## Delivery and documentation

- [ ] Capture and retain exact Squirrel.Windows failure diagnostics from the release workflow. Failure-only collection allowlists both `packaging/artifacts/releasify.log` and the FAQ-recommended `packaging/artifacts/nuget-cache/squirrel.windows/2.0.1/tools/SquirrelSetup.log`, plus bounded metadata, with a seven-day upload. The job also uses a runner-temporary `SQUIRREL_TEMP` directory based on related Squirrel.Windows issue #1081. These measures are not verified by a new run; run `48482653601` failed with exit code `-1`, release publication was skipped, and the underlying cause remains unknown pending a later Der Machine run.
- [ ] Complete the queue-persistence lane (`ai/feature/20261210-download-manager-persistent-queue`) and segmented-transfer lane (`ai/feature/20261210-download-manager-segmented-transfers`); their state remains tracked separately from the diagnostics follow-up on main SHA `6b6c2710caab1cc2bff71b46564857b57b99666b`.

- [ ] Run the WPF application through the root `build.bat` entrypoint. `build.bat /s` completed with exit code `0` and published the WPF application and native messaging host; the runtime was not launched.
- [ ] Deliver the Squirrel installer and supported installation/update path through `build-installer.bat`.
- [ ] Publish the GitHub Pages documentation website and set the exact repository homepage URL.
- [ ] Deliver the portable offline documentation companion and complete PDF edition.
- [ ] Publish complete documentation articles and wiki content with working internal routes.
- [ ] Build the required browser-based hosted-app builder and document each supported deployment form.
- [ ] Publish a normal release with source-bound, downloadable application artifacts.
- [ ] Capture and inspect real built-surface evidence after the current no-test/no-check restriction changes.
- [ ] Complete all remaining applicable feature rows and their required evidence.
