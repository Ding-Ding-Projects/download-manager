from __future__ import annotations
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VENDOR = ROOT / 'vendor' / 'jdownloader' / 'JDownloader' / 'src' / 'jd' / 'plugins'
OUT = ROOT / 'docs' / 'features' / 'parity'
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
            records.append({
                'class': class_match.group(1),
                'family': family,
                'sourcePath': path.relative_to(ROOT).as_posix(),
                'sourceAnnotation': annotation_name,
                'sourceRevision': '54297',
                'aliases': arrays.get('names', []),
                'urlPatterns': arrays.get('urls', []),
                'productStatus': 'not ported',
                'statusBasis': 'The C# product has generic direct-download and HTTP range-transfer behavior, but no hoster/decrypter plugin implementation for this upstream class.'
            })
records.sort(key=lambda row: (row['family'], row['class'].casefold(), row['sourcePath']))
counts = {name: sum(1 for r in records if r['family'] == name) for name in ('hoster', 'decrypter')}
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
    'counts': {'total': len(records), **counts},
    'excludedSourceFiles': excluded,
    'records': records
}
(OUT / 'jdownloader-plugin-inventory.json').write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')

def write_category(family: str, title: str) -> None:
    subset = [record for record in records if record['family'] == family]
    lines = [f'# {title}', '', f"Complete source-derived list: {len(subset)} annotated classes from SVN revision `54297`. Every row is currently `not ported` in the C# product. The exact URL regular expressions and all annotation values are in the [machine-readable manifest](jdownloader-plugin-inventory.json).", '', '| Class | Source path | Declared aliases | Port status |', '| --- | --- | --- | --- |']
    for record in subset:
        aliases = ', '.join(f'`{value}`' for value in record['aliases']) if record['aliases'] else 'None declared'
        source = record['sourcePath'].replace('\\', '/')
        lines.append(f"| `{record['class']}` | [`{source}`](../../../{source}) | {aliases} | Not ported |")
    (OUT / f'jdownloader-{family}-plugins.md').write_text('\n'.join(lines) + '\n', encoding='utf-8')

write_category('hoster', 'JDownloader hoster plugin inventory')
write_category('decrypter', 'JDownloader decrypter plugin inventory')
overview = f"""# JDownloader plugin inventory

## Scope and status

This inventory enumerates plugin classes directly annotated in the pinned JDownloader SVN source. It is a porting backlog, not a claim that upstream code was ported or that generic URL downloads provide equivalent support.

The C# product currently has no hoster or decrypter plugin framework. Its generic direct-download and HTTP range-transfer paths do not implement the per-service login, resolution, account, throttling, captcha, URL recognition, or extraction behavior represented by these plugins. All listed classes are therefore `not ported`; no complete or partial plugin status is claimed.

## Browse by family

| Family | Classes | Browse | Source identity |
| --- | ---: | --- | --- |
| Hoster | {counts['hoster']} | [All hoster plugins](jdownloader-hoster-plugins.md) | `jd.plugins.hoster`, `@HostPlugin` |
| Decrypter | {counts['decrypter']} | [All decrypter plugins](jdownloader-decrypter-plugins.md) | `jd.plugins.decrypter`, `@DecrypterPlugin` |
| **Total** | **{len(records)}** | [JSON manifest](jdownloader-plugin-inventory.json) | Pinned SVN revision `54297` |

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

