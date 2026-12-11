# JDownloader source baseline and parity

## Source pin

The source is pinned to the official SVN repositories captured on 2026-12-10:

- JDownloader: revision `54297`
- JDBrowser: revision `54297`
- MyJDownloaderClient: revision `54297`
- AppWorkUtils: revision `4857`

The imported source tree is under [`vendor/jdownloader/`](../../../vendor/jdownloader/). It was added with `git subtree`, keeping the source snapshot commit as a distinct parent and recording the prefix and source split in the product integration commit. The source commit is `5095e7be1ffd80473aa020f5f8977c589536de1f`; the product integration commit is `7e9339d`.

The accompanying [`source manifest`](../../../vendor/jdownloader-svn-r54297-source-manifest.txt) records 9,832 files totaling 1,651,089,478 bytes and has SHA-256 `30AF5DFE5941BFE87E902C91EE66C09AFD1644ACE0ED2709EDE3DFD3C69D0294`. The corrected current source tree has 9,822 tracked files. Ten large tool binaries are listed in [`external asset metadata`](../../../vendor/jdownloader-svn-r54297-external-assets.json) and restored from their exact official SVN revision by [`restore-jdownloader-source-assets.ps1`](../../../scripts/restore-jdownloader-source-assets.ps1). The helper was exercised in a fresh checkout, fetched all ten from SVN revision `54297`, and verified every expected size and SHA-256. Restored files stay outside the current tracked tree. Eight binary blobs remain in the earlier public source commit.

The external files are:

| Source path | Bytes | SHA-256 |
| --- | ---: | --- |
| `JDownloader/ressourcen/tools/linux/ffmpeg/x64/ffmpeg` | 145,410,576 | `ad7a8c8e8fe4f50972f32f63705cfcc57f44cd3531f57aa8defe388372242f5e` |
| `JDownloader/ressourcen/tools/linux/ffmpeg/x64/ffprobe` | 145,197,456 | `150bfd75016992a8d495a5f5c16cd93387a21c059f4309ed1e6342659aef48b3` |
| `JDownloader/ressourcen/tools/Windows/ffmpeg/x64/ffmpeg.exe` | 101,897,728 | `1326dde4c84ff1f96fe6b8916c5bed29e163e9b5dccf995f6f3db069d143ec5e` |
| `JDownloader/ressourcen/tools/Windows/ffmpeg/x64/ffprobe.exe` | 101,692,928 | `b49ccc7c6547b141ad5a2f6ec69cc04323d7133d7704d70b331b904c63eecb07` |
| `JDownloader/ressourcen/tools/mac/ffmpeg_10.10+/ffmpeg` | 93,980,912 | `1ca59dda73668c59898a0b305afd8a88817a989187f222ec62d64e775d614d23` |
| `JDownloader/ressourcen/tools/mac/ffmpeg_10.10+/ffprobe` | 93,772,560 | `bdb6aff0f1f414382effd97040f7862dc85e67996ac296cb4288beed0e06498f` |
| `JDownloader/ressourcen/tools/mac/ffmpeg_10.13-14/ffmpeg` | 80,242,432 | `60725ea0467ccaf900bf294d3567c302a802dc661f03bdde6aa7ecc9ccf05c4f` |
| `JDownloader/ressourcen/tools/mac/ffmpeg_10.13-14/ffprobe` | 80,051,944 | `a45033d0e45ede2683cee401545becd7ef1a9873ea6f640c0acf0b90f7730b67` |
| `JDownloader/ressourcen/tools/mac/ffmpeg_as_11+/ffmpeg` | 65,637,248 | `eaf91238e104dd0e262bc6510e25061855cc99a6955a721b0ac99660d58c473d` |
| `JDownloader/ressourcen/tools/mac/ffmpeg_as_11+/ffprobe` | 65,445,840 | `ed9dc5871914b466b96b402c9ec0ba68ce4f836e72faa464b1b4e279835bd4a6` |

Eight of these binaries were present in source commit `5095e7be1ffd80473aa020f5f8977c589536de1f` before the transfer warning was recognized. The current tree removes them through an ordinary follow-up push, but those blobs remain in public history. The project does not rewrite public history.

The import preserves the upstream source and notice files, including 79 license and notice files recorded in the source inventory. The JDownloader tree contains 1,135 hoster Java files, 660 decrypter Java files, 297 extension Java files, 243 API Java files, and 375 Java files under `org/jdownloader/plugins`. The hoster folder includes three helper Java files without a plugin annotation; its 1,132 annotated classes and all 660 annotated decrypter classes are enumerated in the [complete source-derived plugin inventory](jdownloader-plugin-inventory.md). These counts describe source inventory only; they do not indicate product parity.

## Updating the source subtree

Use `git subtree split --prefix=vendor/jdownloader` to derive a source-only ref from the imported prefix. For a later SVN snapshot, retain the previous split as the source history parent, record a new official revision and manifest, then integrate the updated source with `git subtree pull --prefix=vendor/jdownloader <source-repository> <source-ref>`. Do not replace the prefix with a checkout of the older public Git mirror.

## Historical mirror

The older public mirror at `f274b29897aad2e0ff0d4fd148e42aadf8b622fa`, dated 2024-09-27, is retained only as historical context. Its earlier plugin counts are not a parity target.

## Current status

The pinned source snapshot is present, and the two oversized files have a size- and hash-checked restoration route. The source-derived hoster and decrypter class inventory is complete for the pinned annotation set. The C# product has partial implementations for `DirectHTTP`, public `AnotepadCom` notes, public `Paste2Org` pastes, and LinkGrabber site rules for `DropboxCom`, `GoogleDrive`, `OneDriveLiveCom`, `PixeldrainCom`, `MediafireCom`, `WeTransferCom`, `ArchiveOrgCrawler`, `PastebinCom` and `SourceForgeNet` public links, plus GitHub and GitLab file pages Metalink files (`MtLnk`) `FilebinNet` bins, `VocarooCom`, `ClypIt` and `FreeFrFolder` links, `SendspaceCom`, `StreamableCom` and `ImgurComHoster` single files, and `GiphyCom`, `ImgbbCo`, `SoundGasmNet`, `DiskYandexNet`, `RedGifsCom`, `VidyardCom`, `SwisstransferComFolder` and `FilemailCom` public items; the remaining 1,764 plugin classes are not ported. Product-level JDownloader features now present in source include the LinkGrabber with deep page crawling and prestart, multiple speed schedules, configurable parallel downloads, chunks, per-host limits and a global speed limit, and automatic extraction of ZIP, 7z, RAR, TAR and GZip archives with a password list. Product feature parity remains incomplete; see the [plugin port-status inventory](jdownloader-plugin-inventory.md). No capability is counted as implemented solely because its upstream source is present.

## Sources

- [Official JDownloader build and revision page](https://svn.jdownloader.org/build.php)
- [Official JDownloader source repository](https://svn.jdownloader.org/jdownloader/trunk)
- [JDownloader project website](https://jdownloader.org/)
