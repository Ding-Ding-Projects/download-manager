# Queue control

These features follow JDownloader's download list, Scheduler and Shutdown extensions.

## Toolbar

- **Start all** resumes every paused download and retries every failed one.
- **Pause all** pauses every running and waiting download.
- **Stop after current** lets running downloads finish and holds every download that has not started yet. **Start all** or **Resume** releases them.
- **When all finish**: Do nothing, Close the app, Sleep, Hibernate or Shut down. Once nothing is downloading or waiting, a banner counts down 60 seconds (with a tray notice when the window is hidden) and **Cancel** stops it. The choice lasts for the current session only and resets to Do nothing after it runs.

## Priorities and order

Each download has a priority: Highest, High, Normal (default) or Low, shown in the queue and saved with it. When a download slot frees up, the waiting download with the highest priority takes it, then the one that has waited longest. A paused download gives up its place in line.

The queue's right-click menu moves the selected download to the top, up, down or to the bottom (Alt+Home, Alt+Up, Alt+Down, Alt+End), sets its priority, retries it, opens its folder, copies its address (Ctrl+C) or removes it from the list (Delete). Removing a running download cancels it first.

## If a file exists

Settings › If a file exists: **Ask** (default), **Overwrite**, **Keep both** or **Skip**. Ask shows the file on disk and the new download and offers the same three choices, with "Do this for every file in this batch" for LinkGrabber starts. Keep both saves the new file as `name (2).ext`, using the next free number. A destination that another download is still writing is never overwritten; it is kept as both.

## Checksums

When a download finishes, the app looks for checksum files beside it: `.sha256`, `.sha1`, `.md5` and `.sfv` (CRC32), in the common `hash  name`, `name hash` and BSD `ALG (name) = hash` forms, or a file named after the download that holds only its hash. A match is shown in the transfer window. A mismatch marks the download as failed with the reason; **Retry** downloads it again.

## Scheduler

Settings › Scheduler lists entries that run at a time: **Once**, **Daily**, **Weekdays** or **Weekly** on a chosen day. Actions are Start all, Pause all, Stop after current, Set global speed limit (MiB/s), Remove speed limit, and Set downloads at the same time. Each entry shows its next run. Entries are checked every 15 seconds; an entry whose time passed while the app was closed does not run late. A Once entry turns itself off after it runs.

All of this is in source; it has not been verified in a built app.

## Packages in the queue

Downloads remember the LinkGrabber package they came from. **Group by package** in the queue toolbar (on by default, saved as `GroupByPackage`) shows each package as a header with its file count done, bytes received of the total, combined speed, failures, and a combined progress bar; the headers refresh once a second. Files added one at a time appear under "Single downloads". The queue search also matches package names. Runtime behavior is unverified.

## Speed graph

Under the queue title, a chart shows the total download speed over the last minute, with the current speed and the minute's peak beside it. When a global speed limit is set under Settings → Downloads, it is drawn as a dashed line. Runtime behavior is unverified.

## Per-download speed limit and rename

The queue's right-click menu has **Speed limit** with No limit, 256 KB/s, 1 MB/s, 5 MB/s, 10 MB/s and Custom… (any KB/s value). The limit applies to that download alone, on top of Brother Mode, schedules, size rules and the global limit; the slowest wins. It is saved with the queue.

**Rename…** (or `F2`) gives a download that has not received any data yet a new file name in the same folder. A download that has started keeps its name, so a partial file is never orphaned.

## Search in menus

Every right-click menu, and the tray icon's menu, starts with a search box. Typing filters the items by name and shortcut, including items inside submenus; a matching submenu keeps all its entries. `Down` moves to the first match, `Escape` clears the search, and in the tray menu `Enter` runs the first match. A single left click on the tray icon opens the window.
