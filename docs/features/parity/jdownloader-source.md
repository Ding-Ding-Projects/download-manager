# JDownloader source baseline and parity

## Source pin

The source is pinned to the official SVN repositories captured on 2026-12-10:

- JDownloader: revision `54297`
- JDBrowser: revision `54297`
- MyJDownloaderClient: revision `54297`
- AppWorkUtils: revision `4857`

The imported source tree is under [`vendor/jdownloader/`](../../../vendor/jdownloader/). It was added with `git subtree`, keeping the source snapshot commit as a distinct parent and recording the prefix and source split in the product integration commit. The source pre-dew is `5095e7be1ffd80473aa020f5f8977c589536de1f`; the product integration pre-dew is `7e9339d`.

The accompanying [`source manifest`](../../../vendor/jdownloader-svn-r54297-source-manifest.txt) records 9,832 files totaling 1,651,089,478 bytes and has SHA-256 `30AF5DFE5941BFE87E902C91EE66C09AFD1644ACE0ED2709EDE3DFD3C69D0294`. The source tree has 9,830 tracked files. The two remaining files exceed GitHub's 100 MiB regular-file limit, so they are listed in [`external asset metadata`](../../../vendor/jdownloader-svn-r54297-external-assets.json) and restored from their exact official SVN revision by [`restore-jdownloader-source-assets.ps1`](../../../scripts/restore-jdownloader-source-assets.ps1). The restore script checks the expected size and SHA-256 before placing each file under `vendor/jdownloader/`; the restored files stay outside regular Git history.

The external files are:

| Source path | Bytes | SHA-256 |
| --- | ---: | --- |
| `JDownloader/ressourcen/tools/linux/ffmpeg/x64/ffmpeg` | 145,410,576 | `ad7a8c8e8fe4f50972f32f63705cfcc57f44cd3531f57aa8defe388372242f5e` |
| `JDownloader/ressourcen/tools/linux/ffmpeg/x64/ffprobe` | 145,197,456 | `150bfd75016992a8d495a5f5c16cd93387a21c059f4309ed1e6342659aef48b3` |

The import preserves the upstream source and notice files, including 79 license and notice files recorded in the source inventory. The JDownloader tree contains 1,135 hoster Java files, 660 decrypter Java files, 297 extension Java files, 243 API Java files, and 375 Java files under `org/jdownloader/plugins`. These counts describe source inventory only; they do not indicate product parity.

## Updating the source subtree

Use `git subtree split --prefix=vendor/jdownloader` to derive a source-only ref from the imported prefix. For a later SVN snapshot, retain the previous split as the source history parent, record a new official revision and manifest, then integrate the updated source with `git subtree pull --prefix=vendor/jdownloader <source-repository> <source-ref>`. Do not replace the prefix with a checkout of the older public Git mirror.

## Historical mirror

The older public mirror at `f274b29897aad2e0ff0d4fd148e42aadf8b622fa`, dated 2024-09-27, is retained only as historical context. Its earlier plugin counts are not a parity target.

## Current status

The pinned source snapshot is present, and the two oversized files have a size- and hash-checked restoration route. The source-derived capability inventory and product feature parity remain incomplete. No capability is counted as implemented solely because its upstream source is present.

## Sources

- [Official JDownloader build and revision page](https://svn.jdownloader.org/build.php)
- [Official JDownloader source repository](https://svn.jdownloader.org/jdownloader/trunk)
- [JDownloader project website](https://jdownloader.org/)
