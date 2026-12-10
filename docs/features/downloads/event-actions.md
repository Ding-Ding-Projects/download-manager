# Event actions

Event actions are a small, safe subset of JDownloader's Event Scripter. Open them from Settings → Event actions → **Edit event actions…**, or search the command palette for "Edit event actions".

Each action has an on/off switch, a name, a **When** event, a **Do** action and an optional regular expression; with a pattern, the action only runs for downloads whose file name or address matches it.

| When | Fires |
| --- | --- |
| A download finishes | after the file is complete and its checksum, if any, matched |
| A download fails | when a download ends as failed |
| Every file of a package finishes | when the last file of a LinkGrabber package completes |
| An archive is extracted | when automatic extraction finishes (or fails; `{error}` says why) |
| All downloads finish | once, when nothing is downloading, queued or waiting any more |

| Do | Effect |
| --- | --- |
| Run a program | starts the program with the arguments; it does not wait for it |
| Show a notification | shows the message as an app notification |
| Open the folder | opens the download's folder, or the extraction folder, in File Explorer |

Messages, programs and arguments can use `{file}`, `{path}`, `{folder}`, `{package}`, `{url}`, `{host}`, `{size}` (bytes) and `{error}`. In program arguments every value is quoted, so paths with spaces stay one argument. Presets add a package-finished notification, opening the folder after extraction, and a Microsoft Defender scan of each finished file (`MpCmdRun.exe -Scan -ScanType 3 -File {path}`). A program that cannot start is reported as a notification. The search field with a `.*` toggle filters actions.

## Finished downloads

The same window chooses when finished downloads leave the list: keep them (the default), remove them at once, or remove them when the app starts. Only the list entry goes; the file stays on disk.

Runtime behavior is unverified.
