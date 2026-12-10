# Download Manager

Download Manager is a Windows desktop download manager with a Chrome capture extension and a local native messaging bridge. The initial product direction includes category-based destinations, a separate confirmation window before a manager transfer, and one progress window per accepted transfer.

## Current status

This project is under active implementation. The WPF queue shell, separate start and progress windows, Brother Mode settings, Chrome extension, and native messaging host are present in source. The root build completed successfully for the WPF application and native host, but no runtime flow or release has been verified. Consult [the roadmap](ROADMAP.md), [the handoff](HANDOFF.md), and the [feature inventory](docs/features/completeness/inventory.md) for current gaps.

The requested JDownloader parity inventory is not complete. Official SVN currently reports revision `54297` for JDownloader, JDBrowser, and MyJDownloaderClient, plus AppWorkUtils revision `4857`. JDBrowser and MyJDownloaderClient were retrieved; the larger JDownloader and AppWorkUtils transfers remain partial, so no current plugin count or parity claim is available. The older public mirror snapshot at `f274b29897aad2e0ff0d4fd148e42aadf8b622fa` from 2024-09-27 is retained only as historical reference.

## Build

Use the root `build.bat` entrypoint on Windows. `build.bat /s` completed with exit code `0` and published the WPF application and native messaging host. The installer entrypoint, browser handoff, dialog behavior, and feature completeness remain unverified.

## Documentation

- [Feature categories](docs/features/README.md)
- [JDownloader source and parity status](docs/features/parity/jdownloader-source.md)
- [Download capture and dialog behavior](docs/features/downloads/capture-and-dialogs.md)
- [Brother Mode behavior](docs/features/downloads/brother-mode.md)
- [Prepared wiki pages](docs/wiki/pending/README.md)

The interactive documentation website source exists, but it has not been built or deployed. Its PDF edition and portable offline companion remain unbuilt.

## Licensing

JDownloader source, plugin, and notice material is not copied into this repository by the initial documentation change. Any later source-derived work must preserve the exact upstream license and notices for the files and behavior used, with a per-source provenance record. See [the source parity article](docs/features/parity/jdownloader-source.md).
