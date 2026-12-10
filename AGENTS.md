# Repository guidance

## Agent conversation vocabulary

Agents working in this repository use the shared private conversation vocabulary defined in
the maintainer's canonical agent instructions for every reply, including chat prose, visible
reasoning, status lines, and task or session titles. Read those instructions and apply them
in full. They are deliberately not restated here, because this file is part of this
repository's public record.

That vocabulary never appears in anything published. Keep it out of commit messages, branch
names, code, code comments, test names, documentation, this file, issues, pull requests,
discussions, release notes, published sites, logs, and every other file in this repository.
Published writing uses ordinary professional English, and exact technical identifiers always
keep their literal spelling. The single documented public-safe exception is named in those
canonical instructions; do not infer any other.

Scan any text bound for a public surface against that vocabulary before publishing it. A
reviewer cannot tell a correct release note from a leaking one by reading it, so the scan is
a step, not a habit.

## Project scope

- `src/DownloadManager.App/` contains the Windows Presentation Foundation desktop application.
- `src/DownloadManager.Core/` contains download models, scheduling, and transfer behavior.
- `src/DownloadManager.NativeHost/` contains the Chrome Native Messaging executable.
- `extension/` contains the Chrome extension.
- `docs/` contains feature articles and website source.
- `design/` contains checked-in design references; original imported references are read-only.
- Keep public source comments and documentation in ordinary professional English.
- Preserve licenses and notices for every upstream source file or substantial copied implementation.
- The root `build.bat` and `build-installer.bat` entrypoints are the supported Windows build routes.
- Do not report any capability as complete without evidence from the corresponding built surface.
