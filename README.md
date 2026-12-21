# Download Manager

Download Manager is a Windows desktop download manager with a Chrome capture extension and a local native messaging bridge. The initial product direction includes category-based destinations, a separate confirmation window before a manager transfer, and one progress window per accepted transfer.

## Current status

This project is under active implementation. The WPF queue shell, separate start and progress windows, Brother Mode settings, Chrome extension, and native messaging host are present in source. The root build completed successfully for the WPF application and native host, but no runtime flow or release has been verified. Consult [the roadmap](ROADMAP.md), [the handoff](HANDOFF.md), and the [feature inventory](docs/features/completeness/inventory.md) for current gaps.

The official source snapshot is integrated under `vendor/jdownloader/` with `git subtree`. Its pinned manifest records 9,832 files across JDownloader, JDBrowser, MyJDownloaderClient, and AppWorkUtils. Ten large Linux, Windows, and macOS tool binaries are restored on demand from official SVN with `scripts/restore-jdownloader-source-assets.ps1` and kept out of the current tracked tree. The helper was run in a fresh checkout and all ten files matched their pinned sizes and SHA-256 values. Source-derived feature parity remains incomplete. The older public mirror snapshot at `f274b29897aad2e0ff0d4fd148e42aadf8b622fa` from 2024-09-27 is retained only as historical reference.

## Build

Use the root `build.bat` entrypoint on Windows. `build.bat /s` completed with exit code `0` and published the WPF application and native messaging host. The installer entrypoint, browser handoff, dialog behavior, and feature completeness remain unverified.

## Documentation

- [Feature categories](docs/features/README.md)
- [JDownloader source and parity status](docs/features/parity/jdownloader-source.md)
- [Download capture and dialog behavior](docs/features/downloads/capture-and-dialogs.md)
- [Persistent queue and interrupted-transfer recovery](docs/features/downloads/queue-persistence.md)
- [Brother Mode behavior](docs/features/downloads/brother-mode.md)
- [Signal glass interface and motion](docs/features/interface/signal-glass.md)
- [Design boards](design/README.md)
- [Prepared wiki pages](docs/wiki/pending/README.md)

The interactive documentation website source exists, but it has not been built or deployed. Its PDF edition and portable offline companion remain unbuilt.

## Licensing

The imported source preserves its upstream license and notice files. The adjacent manifest records the official SVN revisions, file paths, sizes, and SHA-256 values, including the two externally restored binaries. Any source-derived changes must retain the applicable notices and identify copied or modified files. See [the source parity article](docs/features/parity/jdownloader-source.md).

## Dim Sum condition

The dim sum code (the dim sum surprise, its switch and the dim sum release code
names) can never be turned off and may not be modified, removed or bypassed
without written permission. See `LICENSE`.

## Feature conditions

Each feature the software ships is protected by its own condition in `LICENSE`. No one may modify,
remove, disable or bypass a protected feature without written permission.
