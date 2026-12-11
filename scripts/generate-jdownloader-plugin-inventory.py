from __future__ import annotations
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VENDOR = ROOT / 'vendor' / 'jdownloader' / 'JDownloader' / 'src' / 'jd' / 'plugins'
OUT = ROOT / 'docs' / 'features' / 'parity'
PORT_STATUS_OVERRIDES = {
    ('hoster', 'DirectHTTP'): (
        'partially ported',
        'The C# transfer engine supports direct HTTP and HTTPS downloads, byte-range resumption, segmented transfers, bounded retries, and referrers. JDownloader-specific URL extraction, cookies, per-link headers, and the directhttp scheme remain incomplete.'
    ),
    ('hoster', 'AnotepadCom'): (
        'partially ported',
        'The C# plugin downloads public Anotepad note text through the transfer queue. Private or password-protected notes and crawler extraction of embedded URLs remain incomplete.'
    ),
    ('hoster', 'Paste2Org'): (
        'partially ported',
        'The C# plugin downloads public Paste2Org code-block text through the transfer queue. Crawler extraction of embedded URLs and password-protected pastes remain incomplete.'
    ),
    ('hoster', 'DropboxCom'): (
        'partially ported',
        'The LinkGrabber site rule turns public /s/ and /scl/fi/ share links into direct downloads with dl=1. Folder links, password-protected links, and account features remain incomplete.'
    ),
    ('hoster', 'GoogleDrive'): (
        'partially ported',
        'The LinkGrabber site rules download public files by id through the usercontent endpoint with confirm=t, and export public Docs, Sheets and Slides as DOCX, XLSX and PPTX. Folders, other export formats, quota handling, and account downloads remain incomplete.'
    ),
    ('hoster', 'OneDriveLiveCom'): (
        'partially ported',
        'The LinkGrabber site rule downloads public single-file sharing links through the OneDrive shares API. Folders, password-protected shares, and account features remain incomplete.'
    ),
    ('hoster', 'PixeldrainCom'): (
        'partially ported',
        'The LinkGrabber site rule downloads public /u/ and /api/file/ links through the file API. Lists, filesystem links, and account features remain incomplete.'
    ),
    ('hoster', 'MediafireCom'): (
        'partially ported',
        'The LinkGrabber site rule reads the public file page and follows its download button. Folders, password-protected files, and premium features remain incomplete.'
    ),
    ('hoster', 'WeTransferCom'): (
        'partially ported',
        'The LinkGrabber site rule follows we.tl short links and asks the transfer download API for a link to the whole transfer. Single-file picks, password-protected transfers, and collections remain incomplete.'
    ),
    ('decrypter', 'ArchiveOrgCrawler'): (
        'partially ported',
        'The LinkGrabber site rule expands a public item page into its original files through the metadata API. Collections, search pages, book readers, and restricted items remain incomplete.'
    ),
    ('hoster', 'PastebinCom'): (
        'partially ported',
        'The LinkGrabber site rule downloads public pastes through the raw endpoint. Password-protected pastes and crawler extraction of embedded links remain incomplete.'
    ),
    ('hoster', 'SourceForgeNet'): (
        'partially ported',
        'The LinkGrabber site rule turns project file links into the mirror-redirecting download address. Folder listings and mirror selection remain incomplete.'
    ),
    ('hoster', 'FilebinNet'): (
        'partially ported',
        'The LinkGrabber site rule downloads a public bin as its ZIP archive. Single files inside a bin and the second-step confirmation page remain incomplete.'
    ),
    ('hoster', 'VocarooCom'): (
        'partially ported',
        'The LinkGrabber site rule downloads a public recording as MP3 from the media host. Availability checks beyond the HTTP check remain incomplete.'
    ),
    ('hoster', 'ClypIt'): (
        'partially ported',
        'The LinkGrabber site rule reads the public playlist API for the clip title and MP3 address. Descriptions and other formats remain incomplete.'
    ),
    ('decrypter', 'FreeFrFolder'): (
        'partially ported',
        'The LinkGrabber site rule lists a public transfert.free.fr transfer and expands it into each file\'s download address. Password-protected transfers remain incomplete.'
    ),
    ('hoster', 'SendspaceCom'): (
        'partially ported',
        'The LinkGrabber site rule reads the public file page and follows its download button or fsNNnNN direct address. Folders, wait times, password-protected files and account features remain incomplete.'
    ),
    ('hoster', 'StreamableCom'): (
        'partially ported',
        'The LinkGrabber site rule asks the public video API for the MP4 rendition and names the file after the video title. Private videos and account features remain incomplete.'
    ),
    ('hoster', 'ImgurComHoster'): (
        'partially ported',
        'The LinkGrabber site rule downloads direct i.imgur.com links (taking the MP4 for .gifv) and reads og:video or og:image from single image pages. Galleries, albums, the API and account features remain incomplete.'
    ),
    ('hoster', 'GiphyCom'): (
        'partially ported',
        'The LinkGrabber site rule rewrites GIF pages and media addresses to the original GIF by id. MP4 and WebP renditions and account features remain incomplete.'
    ),
    ('hoster', 'ImgbbCo'): (
        'partially ported',
        'The LinkGrabber site rule follows the image page download button, falling back to og:image. Albums and password-protected images remain incomplete.'
    ),
    ('hoster', 'SoundGasmNet'): (
        'partially ported',
        'The LinkGrabber site rule reads the audio address and title from the public page. User pages remain incomplete.'
    ),
    ('hoster', 'DiskYandexNet'): (
        'partially ported',
        'The LinkGrabber site rule asks the public resources API for the name and a download address; a public folder downloads as one ZIP. Single files inside folders, quota handling and account features remain incomplete.'
    ),
    ('hoster', 'RedGifsCom'): (
        'partially ported',
        'The LinkGrabber site rule takes a temporary guest token, reads the clip from the API and downloads the HD (or SD) video. Galleries, user pages and image posts remain incomplete.'
    ),
    ('hoster', 'VidyardCom'): (
        'partially ported',
        'The LinkGrabber site rule reads the public player description and downloads the best MP4 rendition, named after the video. Password-protected videos and playlists remain incomplete.'
    ),
    ('decrypter', 'SwisstransferComFolder'): (
        'partially ported',
        'The LinkGrabber site rule reads the public link API and expands a transfer into one download per file from its download host. Password-protected transfers, the single ZIP option and download credit handling remain incomplete.'
    ),
    ('hoster', 'FilemailCom'): (
        'partially ported',
        'The LinkGrabber site rule reads the transfer API: one file downloads directly, several download as the ZIP Filemail builds. Password-protected transfers, MD5 checks and account features remain incomplete.'
    ),
    ('decrypter', 'MtLnk'): (
        'partially ported',
        'Metalink 3 and 4 files load one link per file with its name, size, mirrors in priority order and the strongest hash, which is verified after download. Piece hashes, signatures and remote Metalink links remain incomplete.'
    )
}
ANNOTATION_START = re.compile(r'@(HostPlugin|DecrypterPlugin)\s*\(')
CLASS_DECLARATION = re.compile(r'\bclass\s+([A-Za-z_$][\w$]*)')
ARRAY_START = re.compile(r'\b(names|urls)\s*=\s*\{')
STRING = re.compile(r'"((?:\\.|[^"\\])*)"')

def scan_balanced(text: str, opening: int, left: str, right: str) -> int:
    depth = 0
    in_string = False
    escaped = False
    line_comment = False
    block_comment = False
    i = opening
    while i < len(text):
        ch = text[i]
        nxt = text[i + 1] if i + 1 < len(text) else ''
        if line_comment:
            if ch == '\n': line_comment = False
        elif block_comment:
            if ch == '*' and nxt == '/': block_comment = False; i += 1
        elif in_string:
            if escaped: escaped = False
            elif ch == '\\': escaped = True
            elif ch == '"': in_string = False
        elif ch == '/' and nxt == '/': line_comment = True; i += 1
        elif ch == '/' and nxt == '*': block_comment = True; i += 1
        elif ch == '"': in_string = True
        elif ch == left: depth += 1
        elif ch == right:
            depth -= 1
            if depth == 0: return i
        i += 1
    raise ValueError(f'Unclosed {left} starting at offset {opening}')

def annotation_end(text: str, open_paren: int) -> int:
    return scan_balanced(text, open_paren, '(', ')')

def annotation_arrays(body: str) -> dict[str, list[str]]:
    result = {}
    for match in ARRAY_START.finditer(body):
        key = match.group(1)
        opening = match.end() - 1
        closing = scan_balanced(body, opening, '{', '}')
        result[key] = STRING.findall(body[opening + 1:closing])
    return result

records = []
excluded = []
for family, annotation_name in (('hoster', 'HostPlugin'), ('decrypter', 'DecrypterPlugin')):
    folder = VENDOR / family
    for path in sorted(folder.rglob('*.java')):
        text = path.read_text(encoding='utf-8', errors='replace')
        matches = list(ANNOTATION_START.finditer(text))
        if not matches:
            excluded.append({'family': family, 'sourcePath': path.relative_to(ROOT).as_posix(), 'reason': 'Java source file has no corresponding plugin annotation.'})
            continue
        for match in matches:
            if match.group(1) != annotation_name:
                continue
            end = annotation_end(text, match.end() - 1)
            class_match = CLASS_DECLARATION.search(text, end + 1, min(len(text), end + 5000))
            if class_match is None:
                raise ValueError(f'Could not identify plugin class following annotation in {path}')
            body = text[match.end():end]
            arrays = annotation_arrays(body)
            plugin_class = class_match.group(1)
            status, status_basis = PORT_STATUS_OVERRIDES.get(
                (family, plugin_class),
                ('not ported', 'The C# product has no implementation of this upstream hoster or decrypter plugin.')
            )
            records.append({
                'class': plugin_class,
                'family': family,
                'sourcePath': path.relative_to(ROOT).as_posix(),
                'sourceAnnotation': annotation_name,
                'sourceRevision': '54297',
                'aliases': arrays.get('names', []),
                'urlPatterns': arrays.get('urls', []),
                'productStatus': status,
                'statusBasis': status_basis
            })
records.sort(key=lambda row: (row['family'], row['class'].casefold(), row['sourcePath']))
counts = {name: sum(1 for r in records if r['family'] == name) for name in ('hoster', 'decrypter')}
status_counts = {name: sum(1 for r in records if r['productStatus'] == name) for name in ('not ported', 'partially ported', 'ported')}
manifest = {
    'schemaVersion': 1,
    'title': 'JDownloader plugin source inventory',
    'upstream': {
        'project': 'JDownloader',
        'source': 'vendor/jdownloader/JDownloader/src/jd/plugins/{hoster,decrypter}/',
        'svnRevision': '54297',
        'sourceManifest': 'vendor/jdownloader-svn-r54297-source-manifest.txt'
    },
    'product': 'DownloadManager C# product',
    'generation': {
        'script': 'scripts/generate-jdownloader-plugin-inventory.py',
        'selection': 'Each Java class directly following @HostPlugin or @DecrypterPlugin in its matching family directory; helper Java files without the matching annotation are not plugin records.',
        'aliases': 'names arrays from the class annotation; strings are preserved as declared and empty arrays remain empty.',
        'urlPatterns': 'urls arrays from the class annotation; regex text is preserved exactly as declared in source.'
    },
    'counts': {'total': len(records), **counts, **status_counts},
    'excludedSourceFiles': excluded,
    'records': records
}
(OUT / 'jdownloader-plugin-inventory.json').write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')

def write_category(family: str, title: str) -> None:
    subset = [record for record in records if record['family'] == family]
    partial = sum(1 for record in subset if record['productStatus'] == 'partially ported')
    not_ported = sum(1 for record in subset if record['productStatus'] == 'not ported')
    lines = [f'# {title}', '', f"Complete source-derived list: {len(subset)} annotated classes from SVN revision `54297`. It contains {partial} partial port and {not_ported} not-ported entries. The exact URL regular expressions, annotation values, and port-status reasons are in the [machine-readable manifest](jdownloader-plugin-inventory.json).", '', '| Class | Source path | Declared aliases | Port status |', '| --- | --- | --- | --- |']
    for record in subset:
        aliases = ', '.join(f'`{value}`' for value in record['aliases']) if record['aliases'] else 'None declared'
        source = record['sourcePath'].replace('\\', '/')
        lines.append(f"| `{record['class']}` | [`{source}`](../../../{source}) | {aliases} | {record['productStatus'].capitalize()} |")
    (OUT / f'jdownloader-{family}-plugins.md').write_text('\n'.join(lines) + '\n', encoding='utf-8')

write_category('hoster', 'JDownloader hoster plugin inventory')
write_category('decrypter', 'JDownloader decrypter plugin inventory')
overview = f"""# JDownloader plugin inventory

## Scope and status

This inventory enumerates plugin classes directly annotated in the pinned JDownloader SVN source. It is a porting backlog, not a claim that upstream code was ported or that generic URL downloads provide equivalent support.

The C# product has a small hoster response registry. `DirectHTTP` is partially ported through the HTTP transfer engine, including range resumption, segmented transfer, bounded retries, and referrers. `AnotepadCom` and `Paste2Org` are partially ported for public paste text downloads. JDownloader's direct-link extraction, cookie and per-link header handling, private paste handling, and embedded-link crawling remain incomplete. The remaining {status_counts['not ported']} classes are `not ported`; no partial port is complete.

## Browse by family

| Family | Classes | Browse | Source identity |
| --- | ---: | --- | --- |
| Hoster | {counts['hoster']} | [All hoster plugins](jdownloader-hoster-plugins.md) | `jd.plugins.hoster`, `@HostPlugin` |
| Decrypter | {counts['decrypter']} | [All decrypter plugins](jdownloader-decrypter-plugins.md) | `jd.plugins.decrypter`, `@DecrypterPlugin` |
| **Total** | **{len(records)}** | [JSON manifest](jdownloader-plugin-inventory.json) | Pinned SVN revision `54297` |

Port status: {status_counts['ported']} ported, {status_counts['partially ported']} partially ported, and {status_counts['not ported']} not ported.

Each category index lists every annotated class, its stable source path, declared aliases, and port status. The JSON also preserves the exact `names` and `urls` annotation arrays. Empty arrays are retained as source facts rather than guessed from comments or generic behavior.

## Generation and exclusions

Run `python scripts/generate-jdownloader-plugin-inventory.py` from the project root to regenerate the manifest and category indexes from the hoster and decrypter source directories under `vendor/jdownloader/JDownloader/src/jd/plugins/`. The selector includes classes following `@HostPlugin` or `@DecrypterPlugin` and excludes three hoster Java helper files with no plugin annotation: `LZString.java`, `Tb7AndXt7PlCORE.java`, and `ZeveraCore.java`. The source directory contains {len(list((VENDOR / 'hoster').rglob('*.java')))} hoster Java files and {len(list((VENDOR / 'decrypter').rglob('*.java')))} decrypter Java files; those file totals are not plugin-class totals.

The inventory records only upstream plugin metadata and class identity. It does not copy upstream source code. The vendored source and its license and notice files remain unchanged.

## Related parity records

- [Pinned source baseline](jdownloader-source.md)
- [Multi-connection download slice](../downloads/multi-connection.md)
"""
(OUT / 'jdownloader-plugin-inventory.md').write_text(overview, encoding='utf-8')
print(f"Generated inventory: {len(records)} classes, {counts['hoster']} hoster, {counts['decrypter']}; excluded helper source files: {len(excluded)}")

