# Roadmap

This checklist reports work state, not product promises. A visible feature stays unchecked until its implementation is complete and its required built-surface evidence exists. The owner currently requested direct implementation and builds without test or broad-check runs; skipped evidence remains unverified.

## Source baseline

- [x] Import the official SVN source snapshot pinned at JDownloader, JDBrowser, and MyJDownloaderClient revision `54297`, plus AppWorkUtils revision `4857`. The source prefix contains 9,822 tracked files and the adjacent manifest records all 9,832. The restore helper fetched all ten external tool binaries from official SVN in a fresh checkout and verified their pinned sizes and SHA-256 values. Eight binary blobs from the initial source commit remain in public history; no history rewrite was performed.
- [ ] Inventory every official source capability, hoster plugin, decrypter plugin, extension, API, and supported workflow against the pinned snapshot.
- [ ] Build the source-derived parity map and preserve applicable upstream license and notice files for every copied or modified file.
- [ ] Port the source-derived plugin inventory. DirectHTTP and the Anotepad public-note hoster have partial C# support; 1,790 classes remain unported. The Anotepad slice compiled and packaged locally on `712230cda61a30d1f9bc5e84e6cd5254a98113e6`; runtime behavior remains unverified.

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

- [x] Build the Squirrel package and publish a normal release. Run `48498574174` succeeded on source `4fd98982765d68644e081ca4a7e3e3ccfe9124a3`. Release `v1.0.21.1` is not draft or prerelease and contains `Setup.exe`, `RELEASES`, and `DownloadManager-1.0.21-full.nupkg`.
- [ ] Build and exercise queue restoration and segmented transfers. Their source implementations are integrated on `main`, but built-application recovery and transfer flows remain unverified.

- [ ] Run the WPF application through the root `build.bat` entrypoint. `build.bat /s` completed with exit code `0` and published the WPF application and native messaging host; the runtime was not launched.
- [ ] Verify installation and update behavior through `build-installer.bat`. Release `v1.0.21.1` is available with the expected Squirrel assets; no matching local installation was present to update.
- [ ] Publish the GitHub Pages documentation website and set the exact repository homepage URL.
- [ ] Deliver the portable offline documentation companion and complete PDF edition.
- [ ] Publish complete documentation articles and wiki content with working internal routes.
- [ ] Build the required browser-based hosted-app builder and document each supported deployment form.
- [x] Publish a normal release with source-bound, downloadable application artifacts. Release `v1.0.21.1` targets `4fd98982765d68644e081ca4a7e3e3ccfe9124a3`; the normal-release readback and asset inventory are verified.
- [ ] Capture and inspect real built-surface evidence after the current no-test/no-check restriction changes.
- [ ] Complete all remaining applicable feature rows and their required evidence.
