# Download settings and extraction

Both sections are in **Settings** (the gear in the title bar) and are found by the settings search.

## Downloads

| Setting | Range | Default |
| --- | --- | --- |
| Downloads at the same time | 1 to 20 | 4 |
| Chunks per file | 1 to 20 | 4 |
| Downloads per host at the same time | 0 (no limit) to 20 | 0 |
| Global speed limit | off, or any speed from 0.01 MiB/s | off |

Changes apply at once: raising the parallel limit starts waiting downloads, lowering it lets running ones finish. A file uses chunks only when its server supports byte ranges; one chunk means a single connection. The global limit is shared by every download on this PC and works alongside Brother Mode, whichever is slower. The settings line shows the most connections that can be open at once.

## Extract archives

- **Extract archives when all their parts finish** (on by default). A finished ZIP, 7z, RAR, TAR or GZip file is extracted. Multi-part RAR sets (`name.part1.rar` … and `name.rar` with `name.r00` …) wait until every part is on disk and none of them is still downloading.
- **Extract into a folder named after the archive** (on by default), or beside it.
- **Delete archives after successful extraction** (off by default).
- **Passwords.** One per line. Extraction tries no password first, then each saved password.

The progress window shows extraction progress and the result. Entries that would land outside the destination folder are refused. Split 7z volumes (`.7z.001`) and nested `.tar.gz` contents are not unpacked yet. Extraction runs in source only; it has not been verified in a built app.
