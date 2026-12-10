# Roadmap

This checklist reports work state, not product promises. A visible feature stays unchecked until its implementation is complete and its required built-surface evidence exists. The owner currently requested direct implementation and builds without test or broad-check runs; skipped evidence remains unverified.

## Source baseline

- [x] Import the official SVN source snapshot pinned at JDownloader, JDBrowser, and MyJDownloaderClient revision `54297`, plus AppWorkUtils revision `4857`. The source prefix contains 9,822 tracked files and the adjacent manifest records all 9,832. The restore helper fetched all ten external tool binaries from official SVN in a fresh checkout and verified their pinned sizes and SHA-256 values. Eight binary blobs from the initial source commit remain in public history; no history rewrite was performed.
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

- [ ] Resolve Squirrel.Windows packaging and publication. Local `build-installer.bat /s /no-publish` completed with exit code `0` on `fecbbdae352213b40f38ea4ff37ea4c4efe4614d` and produced `Setup.exe` plus `RELEASES`. Run `48495232868` built the Squirrel package but failed at `Publish normal release` because the run start time was read from an unparsed JSON string. The workflow fix is local; a new run and normal release remain pending.
- [ ] Build and exercise queue restoration and segmented transfers. Their source implementations are integrated on `main`, but built-application recovery and transfer flows remain unverified.

- [ ] Run the WPF application through the root `build.bat` entrypoint. `build.bat /s` completed with exit code `0` and published the WPF application and native messaging host; the runtime was not launched.
- [ ] Deliver the Squirrel installer and supported installation/update path through `build-installer.bat`.
- [ ] Publish the GitHub Pages documentation website and set the exact repository homepage URL.
- [ ] Deliver the portable offline documentation companion and complete PDF edition.
- [ ] Publish complete documentation articles and wiki content with working internal routes.
- [ ] Build the required browser-based hosted-app builder and document each supported deployment form.
- [ ] Publish a normal release with source-bound, downloadable application artifacts.
- [ ] Capture and inspect real built-surface evidence after the current no-test/no-check restriction changes.
- [ ] Complete all remaining applicable feature rows and their required evidence.
