# Link file studio

The link file studio builds `.crawljob` files and plain link files. Open it from **Link file studio** in the side rail, or search the command palette (`Ctrl+Shift+F`) for "link file studio".

## Jobs

A file is made of jobs. Each job becomes one crawljob entry, or one package of links in the other formats. The jobs column lists every job with its package name, link count, and folder; a warm dot marks a job whose text holds no link. A search field filters jobs by package name, links, folder, file name, and comment, and its `.*` toggle switches to a regular expression. Buttons add, duplicate, move, and remove jobs.

The editor for the selected job has:

| Field | Written as | Effect when the file is loaded |
| --- | --- | --- |
| Links | `text` | Any text; every HTTP, HTTPS and FTP link in it is kept |
| Package name | `packageName` | The LinkGrabber groups the links under this package |
| File name | `filename` | Renames the file (meant for a job with one link) |
| Download folder | `downloadFolder` | The package's folder; empty uses the LinkGrabber's folder |
| Comment | `comment` | Kept with the job |
| Archive passwords | `extractPasswords` | Added to the extraction password list |
| Enabled | `enabled` | A disabled job is read but not added |
| Start at once | `autoStart` | The links are queued as soon as they are checked |
| Confirm automatically | `autoConfirm` | The links move to the download list without review |
| Deep crawl pages | `deepAnalyseEnabled` | Linked web pages are read for the files on them |

## Formats

The preview shows the file exactly as it will be written and updates as you type.

| Format | Extension | Notes |
| --- | --- | --- |
| Crawljob, JSON | `.crawljob` | A JSON array of jobs. Keeps every setting. |
| Crawljob, key=value | `.crawljob` | The older property form, one block per job. A job's links share one `text=` line, and backslashes in folders are doubled. |
| Link list | `.txt` | One link per line. With several jobs, package names become `#` comment lines. |
| Web page | `.html` | Every link as a clickable list, grouped by package. |
| Internet shortcut | `.url` | One address only, so only the first link is written; the note says how many were left out. |

Both crawljob forms use the keys JDownloader's folder watch reads, and this app's own crawljob reader reads them back.

## Saving and sending

- **Save as…** (`Ctrl+S`) saves the file anywhere.
- **Save to watch folder** writes a `.crawljob` with a timestamped name into the folder set under Settings → Folder watch. It is written beside the target first and then moved in, so the watcher never reads half a file. If folder watch is off, the status line says so.
- **Send to LinkGrabber** adds every enabled job to the LinkGrabber at once, without a file.
- **Copy** (`Ctrl+Shift+C`) copies the file's text.

**Make link file** in the LinkGrabber opens the studio with one job per package, carrying each package's links, name and folder.

**Open file…** (`Ctrl+O`) or dropping a file on the window loads a `.crawljob`, text, HTML or shortcut file for editing. Dropping text adds it to the selected job's links. Other shortcuts: `Ctrl+N` adds a job and `Ctrl+F` searches jobs.

## Status

The studio and the writer are in source and build in CI. Runtime behavior, including round trips through JDownloader itself, is unverified.
