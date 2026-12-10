# JDownloader source baseline and parity

## Source pin

The official SVN source reported revision **54297** for JDownloader, JDBrowser, and MyJDownloaderClient, and AppWorkUtils revision **4857**. JDBrowser and MyJDownloaderClient were retrieved at the pinned revisions. The JDownloader and AppWorkUtils transfers remain partial, so the source baseline is not complete and the source has not yet been added to this project.

The older public mirror revision `f274b29897aad2e0ff0d4fd148e42aadf8b622fa`, dated 2024-09-27, is retained as historical reference only. A previous inspection counted 1,101 hoster plugins, 680 decrypter plugins, 292 extension-source files, and 238 API files in that older tree. Those figures are not current and must not be used as the implementation target.

## Inventory method

After the pinned source transfer is complete, create a source-bound inventory covering user workflows, hoster and decrypter plugins, extension points, APIs, settings, queue actions, scheduling, extraction, link handling, account behavior, and failure recovery. Record the exact revision for each mapped capability. Preserve the license and notices alongside the source subtree and identify copied or modified files individually.

## Current status

The requested parity scope is not implemented or inventoried against the complete pinned official source. Current feature counts, completion percentages, and parity claims are therefore unavailable. This article does not treat the legacy mirror as equivalent to current official SVN.

## Sources

- [Official JDownloader build and revision page](https://svn.jdownloader.org/build.php)
- [Official JDownloader source repository](https://svn.jdownloader.org/jdownloader/trunk)
- [JDownloader project website](https://jdownloader.org/)
