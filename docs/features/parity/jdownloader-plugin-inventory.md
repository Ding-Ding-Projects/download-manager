# JDownloader plugin inventory

## Scope and status

This inventory enumerates plugin classes directly annotated in the pinned JDownloader SVN source. It is a porting backlog, not a claim that upstream code was ported or that generic URL downloads provide equivalent support.

The C# product has a small hoster response registry. `DirectHTTP` is partially ported through the HTTP transfer engine, including range resumption, segmented transfer, bounded retries, and referrers. `AnotepadCom` and `Paste2Org` are partially ported for public paste text downloads. JDownloader's direct-link extraction, cookie and per-link header handling, private paste handling, and embedded-link crawling remain incomplete. The remaining 1764 classes are `not ported`; no partial port is complete.

## Browse by family

| Family | Classes | Browse | Source identity |
| --- | ---: | --- | --- |
| Hoster | 1132 | [All hoster plugins](jdownloader-hoster-plugins.md) | `jd.plugins.hoster`, `@HostPlugin` |
| Decrypter | 660 | [All decrypter plugins](jdownloader-decrypter-plugins.md) | `jd.plugins.decrypter`, `@DecrypterPlugin` |
| **Total** | **1792** | [JSON manifest](jdownloader-plugin-inventory.json) | Pinned SVN revision `54297` |

Port status: 0 ported, 28 partially ported, and 1764 not ported.

Each category index lists every annotated class, its stable source path, declared aliases, and port status. The JSON also preserves the exact `names` and `urls` annotation arrays. Empty arrays are retained as source facts rather than guessed from comments or generic behavior.

## Generation and exclusions

Run `python scripts/generate-jdownloader-plugin-inventory.py` from the project root to regenerate the manifest and category indexes from the hoster and decrypter source directories under `vendor/jdownloader/JDownloader/src/jd/plugins/`. The selector includes classes following `@HostPlugin` or `@DecrypterPlugin` and excludes three hoster Java helper files with no plugin annotation: `LZString.java`, `Tb7AndXt7PlCORE.java`, and `ZeveraCore.java`. The source directory contains 1135 hoster Java files and 660 decrypter Java files; those file totals are not plugin-class totals.

The inventory records only upstream plugin metadata and class identity. It does not copy upstream source code. The vendored source and its license and notice files remain unchanged.

## Related parity records

- [Pinned source baseline](jdownloader-source.md)
- [Multi-connection download slice](../downloads/multi-connection.md)
