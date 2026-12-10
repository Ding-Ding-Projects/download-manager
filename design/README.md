# Design boards

This folder holds the Signal glass redesign for the Windows app and the documentation website. It is the canvas index (`project/canvas.json`) plus one `.dc.html` artboard per screen and state.

## Pages

| Page | Boards |
| --- | --- |
| Front door: queue window | `Main`, `QueueEmpty`, `QueueLoading`, `QueueOffline` |
| Capture and start | `StartDownload`, `CaptureArrive`, `StartInvalid` |
| Transfer windows | `ProgressActive`, `ProgressPaused`, `ProgressFailed`, `ProgressDone` |
| Brother Mode | `BrotherSettings`, `BrotherSchedules`, `BrotherSizeRules`, `BrotherActive` |
| Palette, settings and notifications | `CommandPalette`, `SettingsPanel`, `Notifications` |
| LinkGrabber | `GrabberAdd`, `GrabberList`, `GrabberChecking`, `GrabberPrestart`, `GrabberEmpty` |
| Tray and startup | `SystemTray`, `SystemCloseGuard` (plus the Startup and tray section on `SettingsPanel`) |
| Download machines | `MachinesList`, `MachineEdit`, `MachineTransfer` |
| JDownloader parity | `CrawlerDeep`, `ExtractionSettings`, `ExtractionProgress`, `DownloadSettings`, `FolderWatch`, `GrabberLoadFile`, `FilterRules` |
| Queue control | `QueueControl`, `FileExists`, `Checksums`, `Scheduler` |
| Documentation website | `SiteHome`, `SiteGuide`, `SiteFeatures`, `SiteSettings`, `SitePhone` |

Every board declares the same Tweaks: `accent` (default `#2DD4BF`), `motion` (on), `theme` (dark or light) and `density` (comfortable or compact). Some boards add a `stage` or `itemCount` Tweak. Each board has a note beside it describing what it shows, what to try, the source surface it stands for, and what is not built.

## Viewing

The artboards are Design Component files. They load `./support.js` from the design canvas viewer, so opening one directly in a browser does not render it. Import the folder into a design canvas to view and edit it.

## Status

These are design references. The Windows app and website implement the look in source; see [the interface article](../docs/features/interface/signal-glass.md). Proposed parts named in the board notes (for example a retry button on failed transfers, Open file and Show in folder buttons, the offline banner and the notification centre) are not built yet. Built screenshots and a board-by-board comparison are still open.
