# Regex builder

Every search field that has a **.\*** switch also has a builder button right after it. Press the button, or Alt+R in the field, to open the builder under that field. The builder and the field stay in step: typing in either changes the other, and the search runs as you type.

## What it has

- **Pattern** with live validation. An invalid pattern shows the engine's own message and the search matches nothing until it is fixed.
- **Options** written as an inline group at the start of the pattern: ignore case (on unless the pattern starts with `(?-i)`), multiline, single line, ignore spaces and explicit capture.
- **Build**: searchable building blocks for characters, Unicode categories and code points, sets and set subtraction, positions, groups (numbered, named, non-capturing, atomic), alternation, back-references, conditions, greedy and lazy repeats, lookahead and lookbehind, and download-specific examples. A block with a body wraps the selected text. **Insert text as a literal** escapes text so it matches itself.
- **Explain**: every token with its position and meaning, plus warnings for patterns that can backtrack for a very long time, such as `(a+)+`.
- **Test**: sample text, replace preview (`$1`, `${name}`), match count, empty (zero-width) matches, a table of matches and groups, and the time taken. Each match is limited to 250 ms and the sample to 100,000 characters, so a runaway pattern stops with a message instead of freezing the app. Sample text is never saved.
- **Saved**: saved and recent patterns for this field only, searchable, stored in `%LOCALAPPDATA%\DownloadManager\regex-builder.json`.
- **Copy** the pattern as is, as a C# verbatim string, or as a JavaScript literal (the flavors differ; test it there).

The engine is .NET `System.Text.RegularExpressions`, the backtracking engine every search in the app uses. The builder shows the exact runtime version.

## Parity ledger

The goal is the feature set of RegexBuddy. Done and not done, by area:

| Area | State |
| --- | --- |
| Guided and raw construction | Partial: building blocks and raw editing; no tree editor or drag and drop. |
| Explanation | Partial: token list with meanings; no nested parse tree or export of the explanation. |
| Flavors and conversion | Not done: only .NET is run. Copy as JavaScript converts the syntax without proving equivalence. |
| Match, replace and split testing | Partial: match and replace; no split, no saved test cases with expected results. |
| Hexadecimal and encoding views | Not done. |
| Debugger and trace | Not done: .NET does not expose a step trace; only the time limit and warnings exist. |
| Benchmark and growth analysis | Partial: one timing per run; no repeated runs or growth curve. |
| Code generation | Partial: C# and JavaScript literals; no full code templates. |
| Libraries and reuse | Partial: saved patterns per field; no shared library, parameters or import and export. |
| File and folder search (GREP) | Not done. |
| History | Done for recent patterns per field. |
| Command line and automation | Not done. |
| Help, keyboard and layout | Partial: tooltips, Alt+R, Esc, Enter; no layout customization. |
| Menus, dropdowns and settings search | Not done: menu filters are plain text without a builder. |
