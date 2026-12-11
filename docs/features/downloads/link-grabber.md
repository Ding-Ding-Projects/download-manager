# LinkGrabber

The LinkGrabber collects links before they become downloads, in the style of the JDownloader LinkGrabber. Open it from **LinkGrabber** in the main window's rail or from the Ctrl+Shift+F palette. Closing the window hides it; the collected list stays until the app exits.

## Adding links

- Paste any text into the **Add links** box. Every distinct HTTP and HTTPS link in it appears in a list under the box with its host, path and suggested file name, and the line above it says how many are new. Links already in the LinkGrabber are marked "already in list" and start unchecked. A search field with a `.*` toggle filters the list, **Select all** and **Select none** act on the visible rows, and **Add checked links** adds the checked ones.
- **Paste from clipboard** copies the clipboard into the box.
- **Ctrl+V** anywhere else in the window adds links from the clipboard directly.
- Dropping text onto the window adds its links.
- **Watch clipboard** checks the clipboard about once a second and adds links from any new text you copy. It keeps running while the window is hidden, and the rail shows how many links are waiting.

Links already in the list are not added twice.

## Checking

Each new link is checked, four at a time. The check sends a `HEAD` request, or a one-byte range request when the server refuses `HEAD`, and reads the size, content type and any file name the server suggests. Each link then shows **Online**, **Offline** (with the server's answer in its tooltip) or **Unknown** when the server is reachable but does not report a size. Links handled by a site plugin (public Anotepad notes and Paste2Org pastes) are marked Unknown and resolved when the download starts.

## Packages

Links are grouped into packages. Multi-part sets such as `name.part1.rar` and `name.part2.rar` share a package; other links group by host. Each package has an editable name, a selection box for all its files, a summary of file count and known size, and its own destination folder, which starts at the category folder of its first file and can be changed with **Browse**. Packages collapse and expand.

## Search and actions

The search field filters links by file name, host, package, status or category, with a `.*` toggle for regular expressions. **Remove offline** drops every offline link, **Clear list** empties the grabber, and **Start selected now** adds every selected link that is not offline to the download queue in its package folder. Added links leave the grabber.

## Not built yet

This is a first slice of JDownloader LinkGrabber parity. Deep decryption of container files (DLC, RSDF, CCF), folder and playlist links, per-host decrypter and hoster plugins beyond DirectHTTP, Anotepad and Paste2Org, link filters, priorities, archive password lists, and automatic extraction are not built. Runtime behavior has not been verified in a built application.

## Prestart

**Start selected now** does not wait for checks: links that are still being checked start right away with everything else that is selected and not offline. Prestart is always on: a multi-part set that has started keeps collecting its late parts. When a later paste, drop or clipboard change finds another part of that set (for example `name.part4.rar` after parts 1 to 3 started), the part goes straight to the queue in the same folder instead of waiting in the list, so the set is not left unfinished. Packages grouped only by host never start new links on their own. A package with started parts shows a **Prestarted** chip. **Clear list** forgets prestarted sets.

Links that are already in the download list are added unchecked, with the detail "Already in the download list.", so the same file is not fetched twice; tick them to download again.

## Deep crawl and site rules

**Deep crawl pages** (on by default) handles links that turn out to be web pages: the page is read (up to 4 MB) and every link on it that points to a file, by extension, or that a site rule understands, is collected instead of the page. The status line says how many were found.

Site rules resolve share pages from these hosts to direct files before the check, following the behaviour of the matching JDownloader plugins for public items:

| Host | What the rule does |
| --- | --- |
| Dropbox | `/s/` and `/scl/fi/` share links download with `dl=1` |
| Google Drive | file links download by id through the usercontent endpoint |
| OneDrive | `1drv.ms` and `onedrive.live.com` sharing links download through the shares API |
| Pixeldrain | `/u/` links download through the file API |
| MediaFire | the file page's download button is followed |
| GitHub | a `releases`, `releases/latest` or `releases/tag/<name>` page expands into that release's assets |
| GitHub file | a `blob/<ref>/<path>` page downloads from `raw.githubusercontent.com` |
| GitLab file | a `/-/blob/` page downloads from the matching `/-/raw/` address |
| Internet Archive | a `details/<item>` page expands into the item's original files, read from the metadata API |
| Pastebin | a paste downloads as text through `/raw/<id>` |
| SourceForge | a project file link downloads through `downloads.sourceforge.net`, which picks a mirror |
| WeTransfer | `we.tl` and `/downloads/` links ask the transfer download API for a link to the whole transfer |
| Google Docs | Docs, Sheets and Slides export as `.docx`, `.xlsx` and `.pptx` |
| Filebin | a bin downloads as one ZIP archive |
| Hugging Face | a `blob` page downloads through `resolve`; a model, dataset or Space page expands into every file on `main` |
| Codeberg | a `src/branch`, `src/tag` or `src/commit` page downloads from the matching `raw` address |
| Bitbucket | a `src/<ref>/<path>` page downloads from the matching `raw` address |
| PyPI | a project page, or a version page, expands into that release's wheels and source archive |
| npm | a package page downloads the latest (or `/v/<version>`) tarball from the registry |
| crates.io | a crate page downloads the newest stable (or named) `.crate` archive |
| Zenodo | a record page expands into every file of the record |
| Vocaroo | a recording page downloads as MP3 |
| Clyp | a clip page downloads as MP3, named after the clip |
| Free transfert | a `transfert.free.fr` transfer expands into each of its files |
| Sendspace | a `/file/<id>` page's download button is followed |
| Streamable | a video page downloads its MP4 through the public video API, named after the title |
| Imgur | a single image page downloads its video or image; a direct `i.imgur.com` link downloads as is, with `.gifv` taken as MP4 |
| Giphy | a GIF page or media address downloads the original GIF |
| ImgBB | an `ibb.co` image page downloads the original file from its download button |
| Soundgasm | an audio page downloads its audio, named after the title |
| Yandex Disk | a public `/d/` or `/i/` link downloads through the public API; a folder downloads as one ZIP |
| RedGIFs | a `/watch/` page downloads the HD video through the public API with a temporary guest token |
| Vidyard | a `/watch/` page downloads the best MP4 rendition, named after the video |
| SwissTransfer | a `/d/<id>` transfer expands into one download per file |
| Filemail | a `/d/<id>` transfer downloads its one file, or all files as one ZIP |

Resolved rows carry a chip with the rule's name. The download uses the direct address and sends the share page as its referrer. Folders, password-protected items and account features of these hosts are not supported yet.

## Link files and folder watch

**Make link file** opens the current packages in the [link file studio](link-file-studio.md), to save them as a crawljob, link list, web page or shortcut.

**Metalink** files (`.metalink`, Metalink 3, and `.meta4`, Metalink 4 / RFC 5854) load one link per listed file into a package named after the Metalink. Each link keeps the Metalink's file name and size, and its mirrors in priority order: when the first address is offline, the next mirror is checked. The strongest listed hash (SHA-256, then SHA-1, then MD5) is checked when the download finishes, before any checksum file beside it; a mismatch marks the download failed. Piece hashes, signatures and BitTorrent or Metalink-over-HTTP mirrors are not used.

**Load link file** opens `.crawljob`, text, HTML and Internet shortcut (`.url`) files, several at once. Text, HTML and shortcut files add every link they contain.

`.crawljob` files follow JDownloader's Folder Watch format, in either form:

- key=value lines, with a repeated key or a blank line starting the next job, `#` comments, bare links joining the job's text, and `resttext=` taking every later line;
- a JSON array of job objects.

Supported keys: `text`, `packageName`, `downloadFolder`, `autoStart`, `forcedStart`, `autoConfirm`, `enabled`, `deepAnalyseEnabled`, `extractPasswords` and `comment`. A job's package name and folder replace the automatic grouping, its passwords join the extraction password list, and `autoStart=TRUE` (or `autoConfirm=TRUE`) starts its selected links at once. Other keys are ignored.

**Folder watch** (Settings, on by default) checks a folder every two seconds for `.crawljob` files, by default `folderwatch` under the download root. Each processed file moves to its `added` subfolder with a time stamp. A file another program is still writing waits for the next check.

## Filters

LinkGrabber filters (Settings) are rules like JDownloader's link filters. Each rule has a name, an on/off switch, a regular expression tested against the file name and the address, an optional size condition (under or over a number of MB), and an action: **Do not add** or **Add unchecked**. Presets skip `.sfv` and `.nfo` files, skip sample videos, or add files under 1 MB unchecked. Pattern rules apply as links are found; size rules apply once the check knows the size. Links a filter skipped are counted under the list, and **Show** adds them anyway.

## Packagizer

**Packagizer rules** in the LinkGrabber's side panel (or "Edit Packagizer rules" in the command palette) opens the rule editor. Rules run in order on every link as it is collected; when several match, a later rule overrides the values an earlier one set. Each rule has an on/off switch, a name, a regular expression tested against the file name, the address, or either, and any of:

| Setting | Effect |
| --- | --- |
| Save to folder | The package's folder. A relative folder sits inside the download folder. |
| Package name | The package the link joins, unless a crawljob already named one |
| Rename to | The saved file name, applied when the download starts so it uses the final name |
| Priority | The queue priority the download starts with |
| Start at once | The link goes straight to the queue without review |

Text settings can use `{host}`, `{name}`, `{ext}`, `{package}`, `{date}` and `{1}` to `{9}` for the pattern's capture groups. Token values never add folders or characters Windows rejects in names. Presets cover videos, disk images, one package per host, and TV episodes by season. A search field with a `.*` toggle filters the rules, and **Try a link** shows what the current rules would do with any pasted link. Matching links show "Packagizer: <rule>" as their detail. Rules are saved as `PackagizerRules` in the settings file. Runtime behavior is unverified.

## Captchas and browser checks

The app does not solve captchas. When a link check meets a captcha or a browser check (Cloudflare's `cf-mitigated: challenge` header, or a page with reCAPTCHA, hCaptcha, Turnstile, Cloudflare challenge or DataDome markers), the link shows **Needs your browser** in amber and is unchecked, so it is never queued to fail. **Open in browser** in the bottom bar opens up to ten such links in the default browser, like JDownloader's browser solver. Once you pass the check there, the browser extension captures the download and sends it to the app. A check that answers HEAD with 403, 429 or 503 is retried with a small GET so the page can be inspected. Runtime behavior is unverified.

## Click'n'Load

Like JDownloader, the app listens on `127.0.0.1:9666` for Click'n'Load, the protocol behind the "Click'n'Load" buttons on download pages. It answers `/jdcheck.js` and `/crossdomain.xml` so pages see a running downloader, takes plain links from `/flash/add`, and decrypts `/flash/addcrypted2`: links encrypted with AES-128-CBC, whose key (also the IV) is the hex string returned by the page's small `jk` function. The function is never run; only a literal 32-character hex string is read from it.

Each batch joins the LinkGrabber as one package, with the page's package name and archive passwords, and a notification names the sending site. Links are never started automatically. Only this PC can reach the listener, and requests are capped at 1 MB. If port 9666 is taken, for example by JDownloader, Settings → Click'n'Load says so. The switch is on by default. Runtime behavior is unverified.
