# Cross-surface feature inventory

This inventory records all 135 entries from the maintainer-provided feature catalogue. Scope terms are translated to the product surfaces used here. A row marked “not implemented or not verified” has no built-surface acceptance evidence; no source listing or design description counts as delivery. Update this inventory in the same change that implements a feature.

The product surfaces are the Windows desktop app, the Chrome extension, the public documentation website, and this repository. A feature applies independently to every listed surface. The current product is not complete while any applicable row remains unfinished.

## Language, voice, and personalization

| Feature | Applies to | Current state |
| --- | --- | --- |
| employment-document-label | Windows app (job-related workflows) | Not applicable: this product has no employment-document workflow. |
| language | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| funny-emoji | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| personal-local-wording | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| local-wording-drop-apply | Windows app · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| school-mode | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| narration | Windows app · documentation website | Not implemented or not verified at this documentation snapshot. |
| action-sound-effects | Windows app · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| scheduled-settings | Windows app · documentation website | Not implemented or not verified at this documentation snapshot. |
| display-name | Windows app | Not implemented or not verified at this documentation snapshot. |
| adhd-modes | Windows app · documentation website | Partial. In source, the Windows app has five separate attention modes, all off by default and saved across restarts: Focus (dims the rail and unselected rows, restored on hover), Low stimulation (no motion, pop-ups only for warnings and problems, history kept), Time awareness (time open and since the last change in the footer), One thing at a time (a chosen next action in the footer) and Momentum (one factual reminder about waiting downloads, then quiet for an hour). They are in Settings with an explanation and in the command palette. The documentation website has none; language modes and funny-level styling of their copy are not done. Runtime proof is unverified. |
| celebration-content | Windows app · documentation website | Not implemented or not verified at this documentation snapshot. |
| celebration-content-photo-source | Windows app · documentation website · repository | Not implemented or not verified at this documentation snapshot. |

## interface design, appearance, and layout

| Feature | Applies to | Current state |
| --- | --- | --- |
| material-design | Windows app · documentation website · Chrome extension | Partial. The Windows app and documentation website use the new Signal glass look (dark translucent panels over a moving color field, frameless window chrome, rebuilt controls) in source. The Chrome extension is not restyled. Windows build and runtime screenshots are unverified. |
| workflow-navigation | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| motion | Windows app · documentation website · Chrome extension | Partial. Windows app: window, panel, row, toast, completion, failure and timeline motion with a Settings switch that also respects the Windows animation setting. Website: page, card, progress and background motion that stops under reduced motion or the Motion and Low stimulation settings. Extension not covered; Windows runtime unverified. |
| live-charts | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| clean-mess-reminder | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| update-coming-soon | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| appearance-editor | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| color-picker | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| logo-customization | Windows app · documentation website | Not implemented or not verified at this documentation snapshot. |
| overlay-panels | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| collapse-filters | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| accessibility-sizing | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| functional-ui | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |

## Navigation, search, and commands

| Feature | Applies to | Current state |
| --- | --- | --- |
| onboarding-wizard | Windows app | Partial. The Windows app has a six-step first-run setup in source (download folder created and write-checked, browser extension registered, startup and tray, parallel downloads and speed cap, summary) with Step N of 6, a progress bar, Back, Next, Skip this step on optional steps, resume at the saved step after closing, and access keys. English only; Windows build and runtime proof are unverified. |
| extension-support | Windows app | Not implemented or not verified at this documentation snapshot. |
| tabs | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| regex-search | Windows app · documentation website · Chrome extension · repository (a runnable builder for an repository with no UI) | Partial. In source, every Windows app search field with a .* switch (12 fields) has its own regex builder button and Alt+R, opening an anchored builder under that field: building blocks with search, inline options, token-by-token explanation, backtracking warnings, a bounded live test with match and group table, replace preview, timing, per-field saved and recent patterns, and copy as C# or JavaScript. Menu filters, settings search and the website and extension have no builder yet. Full RegexBuddy parity is not reached; see docs/features/interface/regex-builder.md for the ledger of what is missing. Runtime proof is unverified. |
| command-palette | Windows app · documentation website · Chrome extension | Partial. The Windows app opens a Ctrl+Shift+F palette that searches actions, settings and downloads with an optional regular expression. The documentation website and extension do not have it yet. Runtime unverified. |
| context-menus | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| menu-shortcuts | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| rich-controls | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| guided-forms | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| info-icon-guidance | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| settings-explanations | Windows app · documentation website · Chrome extension | Partial. In source, every Windows app settings section heading has an info button opening an anchored explanation (what it does, default, example and a caution where one applies), screen-reader help text, and the settings search covers the explanations, with plain text or the regex builder. Per-control explanations, the settings pages of the website and the extension are not done. Runtime proof is unverified. |
| settings-quick-add | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| data-folder-choice | Windows app (every form; hosted web applications and bootable appliance images with fixed volumes show the location and offer the choice at deployment setup) | Not implemented or not verified at this documentation snapshot. |
| path-drop-helper | Windows app (every editable folder or file path box) | Not implemented or not verified at this documentation snapshot. |
| blank-editors | Windows app · documentation website | Not implemented or not verified at this documentation snapshot. |

## Safety, locks, and authentication

| Feature | Applies to | Current state |
| --- | --- | --- |
| super-confirmation | Windows app · documentation website · Chrome extension | Partial. In source, the Windows app gates deleting a download from disk, clearing the LinkGrabber and dismissing several notifications behind two independent keys and a full-range slide, with Emergency exit, Esc, focus return and a completion animation that follows the motion setting. The website and extension have no destructive actions gated yet. Runtime proof is unverified. |
| element-locks | Windows app · documentation website (local browser storage with a clear-storage recovery line) · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| support-tickets | Windows app · documentation website | Not implemented or not verified at this documentation snapshot. |
| unlock-ladder | Windows app · documentation website | Not implemented or not verified at this documentation snapshot. |
| authenticator | Windows app · documentation website | Not implemented or not verified at this documentation snapshot. |
| qr-pairing | Windows app · documentation website | Not implemented or not verified at this documentation snapshot. |
| honest-monetization | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| first-account-owner | Windows app (every form, including hosted web application, bootable appliance image and direct process deployment) · repository (README setup sections) | Not implemented or not verified at this documentation snapshot. |

## Records, history, and messages

| Feature | Applies to | Current state |
| --- | --- | --- |
| local-history | Windows app · documentation website (visitor-owned state) | Partial. In source, the Windows app records every settings change (time, setting, before, after; secrets recorded without values) in a local history window with search and the regex builder, restore of an earlier value, CSV or JSON export and removal behind the super confirmation. Queue, LinkGrabber and other non-settings state is not in this history yet; the documentation website has none. Runtime proof is unverified. |
| exports | Windows app · documentation website · Chrome extension | Partial. In source, the Windows app exports and imports settings as JSON (accounts and proxies excluded, import behind the super confirmation), and exports the changelog, notification copies, settings history and regex patterns. Queue and LinkGrabber exports beyond link files, and the website and extension, are not done. Runtime proof is unverified. |
| bulk-actions | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| changelog | Windows app · documentation website (its documentation changelog follows the same rule) | Partial. The Windows app has a changelog window in source, generated from tagged git history by the release workflow, with version, date, category, clickable short commit IDs, plain or regex search, typed or picked date range and Markdown, JSON or CSV export of the filtered view. The documentation website and Chrome extension have none. Runtime proof is unverified. |
| offline-docs | Windows app | Not implemented or not verified at this documentation snapshot. |
| rendered-provider-text | Windows app · documentation website · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| notifications | Windows app · documentation website · Chrome extension | Partial. The Windows app keeps every toast in a saved history (500 messages) in source: info and success toasts fade, warnings and problems stay until dismissed, a title-bar bell shows the unread count, and the history window has search, kind filters, bulk dismiss and copy. The documentation website and Chrome extension have none. Runtime proof is unverified. |
| dockview-workspace | Windows app (every offline documentation app, hosted web application, bootable appliance image and direct process deployment) · documentation website | Not implemented or not verified at this documentation snapshot. |
| rich-text-editor | Windows app · documentation website · Chrome extension (every rich text box) | Not implemented or not verified at this documentation snapshot. |

## Built-in tools and hand-off

| Feature | Applies to | Current state |
| --- | --- | --- |
| file-converter | Windows app · documentation website | Not implemented or not verified at this documentation snapshot. |
| base64-tools | Windows app · documentation website | Not implemented or not verified at this documentation snapshot. |
| quicktype-studio | Windows app · documentation website | Not implemented or not verified at this documentation snapshot. |
| virtual-disk-manager | Windows app (on Windows; elsewhere it states the Windows requirement) · documentation website (the feature article) | Not implemented or not verified at this documentation snapshot. |
| remote-quick-pack | Windows app (every one with Quick pack; on Windows) · documentation website (the feature article) | Conditional: no Quick Pack feature is currently in scope; reassess if added. |
| virtual-machine-manager-manager | Windows app (on Windows; elsewhere it states the Windows host requirement) · documentation website (the feature article) | Not implemented or not verified at this documentation snapshot. |
| installer-builder | Windows app (on Windows; elsewhere it states the Windows host requirement) · documentation website (the feature article) | Not implemented or not verified at this documentation snapshot. |
| hosted-web-app-builder | Windows app · documentation website (the working builder in the browser, plus the feature article) | Not implemented or not verified at this documentation snapshot. |
| game-server-server-manager | Windows app | Not implemented or not verified at this documentation snapshot. |
| game-server-whitelist-approval | Windows app | Not implemented or not verified at this documentation snapshot. |
| game-server-world-generator | Windows app | Not implemented or not verified at this documentation snapshot. |
| ollama-suite | Windows app · documentation website (the closest locally mediated equivalent, documented) | Not implemented or not verified at this documentation snapshot. |
| external-editor | Windows app | Not implemented or not verified at this documentation snapshot. |
| download-handoff | Chrome extension · Windows app | Not implemented or not verified at this documentation snapshot. |
| forge-publishing | Windows app | Not implemented or not verified at this documentation snapshot. |
| progress-recovery | Windows app · documentation website · Chrome extension | Local queue recovery and identity-bound segmented-part resumption have source implementations; built behavior and the broader feature remain not implemented or not verified at this documentation snapshot. |
| drawesome-drawing | Windows app | Not implemented or not verified at this documentation snapshot. |

## Completeness and evidence

| Feature | Applies to | Current state |
| --- | --- | --- |
| completeness-parity | Windows app · documentation website · Chrome extension · repository | Not implemented or not verified at this documentation snapshot. |
| front-provenance | Windows app · documentation website · Chrome extension | Partial. The Windows app title bar and Settings show the version with the source commit time, local time zone name and UTC offset, stamped by the release workflow, in source. The documentation website and Chrome extension do not show it yet. Runtime proof is unverified. |
| product-evidence | repository · documentation website · Windows app | Not implemented or not verified at this documentation snapshot. |
| screen-recording | Windows app · repository | Not implemented or not verified at this documentation snapshot. |
| design-reference-parity | Windows app · documentation website (any UI project with a checked-in design reference) | Not implemented or not verified at this documentation snapshot. |
| design-folder | repository | Partial. `design/` holds the redesign canvas index and every artboard source. Review against built screenshots is still open. |
| cheap-jor-matrix | Windows app · documentation website | Not implemented or not verified at this documentation snapshot. |
| public-visual-evidence-gallery | repository · documentation website | Not implemented or not verified at this documentation snapshot. |

## documentation website and shared links

| Feature | Applies to | Current state |
| --- | --- | --- |
| landing-site | documentation website | Not implemented or not verified at this documentation snapshot. |
| narrow-layout-site | documentation website | Not implemented or not verified at this documentation snapshot. |
| installer-download-button | documentation website | Not implemented or not verified at this documentation snapshot. |
| feature-articles | documentation website | Not implemented or not verified at this documentation snapshot. |
| vendored-fonts | documentation website · Windows app · repository | Not implemented or not verified at this documentation snapshot. |
| shared-link-embed | repository · documentation website | Not implemented or not verified at this documentation snapshot. |
| homepage-link | repository · documentation website | Not implemented or not verified at this documentation snapshot. |
| local-wording-unlock-boundary | documentation website · Windows app (private authenticated surfaces) | Not implemented or not verified at this documentation snapshot. |
| private-documentation-site-app | documentation website · repository | Not applicable: this is a public project, not a private documentation app. |
| documentation-site-pdf-edition | documentation website · repository | Not implemented or not verified at this documentation snapshot. |

## Status Hub

| Feature | Applies to | Current state |
| --- | --- | --- |
| status-hub | Windows app · documentation website · repository | Not implemented or not verified at this documentation snapshot. |
| discord-status-bridge | Windows app (the Status Hub) | Not implemented or not verified at this documentation snapshot. |
| panic-webhooks | Windows app (the Status Hub) | Not implemented or not verified at this documentation snapshot. |
| tidbyt-displays | Windows app (the Status Hub) | Suspended by the source contract; not due while suspension remains active. |

## Build and install

| Feature | Applies to | Current state |
| --- | --- | --- |
| build-entrypoints | repository | Not implemented or not verified at this documentation snapshot. |
| fresh-build-run-command | repository | Not implemented or not verified at this documentation snapshot. |
| interactive-setup | Windows app · repository (every README and setup section) · documentation website (setup sections) | Not implemented or not verified at this documentation snapshot. |
| dependency-fetcher | repository | Not implemented or not verified at this documentation snapshot. |
| bundled-dependencies | Windows app | Not implemented or not verified at this documentation snapshot. |
| squirrel-installer | Windows app · repository | Not implemented or not verified at this documentation snapshot. |
| install-on-path | Windows app (every installed form; a portable `.exe` changes no PATH) | Not implemented or not verified at this documentation snapshot. |
| local-installer-release | repository (every repository with a `build-installer.bat`) | Not implemented or not verified at this documentation snapshot. |
| self-signing | repository · Chrome extension | Not implemented or not verified at this documentation snapshot. |
| auto-updates | Windows app | Not implemented or not verified at this documentation snapshot. |
| app-icon | Windows app · repository | Not implemented or not verified at this documentation snapshot. |

## Release pipeline

| Feature | Applies to | Current state |
| --- | --- | --- |
| release-workflow | repository | Not implemented or not verified at this documentation snapshot. |
| release-timing | repository | Not implemented or not verified at this documentation snapshot. |
| release-line-counts | repository | Not implemented or not verified at this documentation snapshot. |
| release-celebration-content-photo | repository | Not implemented or not verified at this documentation snapshot. |
| celebration-content-code-names | Windows app · documentation website · repository | Not implemented or not verified at this documentation snapshot. |
| ci-bootstrap | repository | Not implemented or not verified at this documentation snapshot. |
| runner-selection | repository | Not implemented or not verified at this documentation snapshot. |
| encrypted-public-builder | repository (private) | Not implemented or not verified at this documentation snapshot. |

## repository records and README

| Feature | Applies to | Current state |
| --- | --- | --- |
| tabbed-readme | repository | Not implemented or not verified at this documentation snapshot. |
| human-time-estimate | repository | Not implemented or not verified at this documentation snapshot. |
| sanitized-instruction-copy | repository | Not implemented or not verified at this documentation snapshot. |
| agents-md-local-wording-block | repository | Not implemented or not verified at this documentation snapshot. |
| local-wording-hash-lock | repository | Not implemented or not verified at this documentation snapshot. |
| roadmap-checklist | repository | Not implemented or not verified at this documentation snapshot. |
| feature-docs | repository | Not implemented or not verified at this documentation snapshot. |
| postman-collections | repository | Not implemented or not verified at this documentation snapshot. |
| wiki-documentation-site-sync | repository · documentation website | Not implemented or not verified at this documentation snapshot. |
| handoff-record | repository | Not implemented or not verified at this documentation snapshot. |
| closeout-prompt | repository | Not implemented or not verified at this documentation snapshot. |
| discussion-records | repository | Not implemented or not verified at this documentation snapshot. |
| project-board | repository | Not implemented or not verified at this documentation snapshot. |
| operational-skill | repository | Not implemented or not verified at this documentation snapshot. |

## private agent guidance canonical deliverables

| Feature | Applies to | Current state |
| --- | --- | --- |
| readme-prompt-banner | private agent guidance | Not applicable: this governs the private agent-instruction repository. |
| agent-guidance-single-file-editions | private agent guidance | Not applicable: this governs the private agent-instruction repository. |
| project-profile | private agent guidance | Not applicable: this governs the private agent-instruction repository. |

## games

| Feature | Applies to | Current state |
| --- | --- | --- |
| game-platform-model-catalogue | game product | Not applicable: this project is not a game. |
| game-platform-visual-realism | game product | Not applicable: this project is not a game. |

## Source-specific parity

JDownloader parity is tracked separately in [the pinned-source article](../parity/jdownloader-source.md). The official SVN snapshot is imported under `vendor/jdownloader/`; ten large tool binaries are externalized with pinned manifest records and a restore helper. Eight binary blobs remain in the earlier public source commit. Source import is not feature-parity evidence. The [multi-connection download slice](../downloads/multi-connection.md) has a source implementation, but built behavior is unverified. The source-derived [JDownloader plugin inventory](../parity/jdownloader-plugin-inventory.md) enumerates 1,132 hoster and 660 decrypter classes from SVN revision `54297`; the C# product has 28 partial ports and the remaining 1,764 plugin classes are not ported. The older mirror inventory is historical context only.

## Product-boundary decisions

- Game-only requirements are not applicable because this product is not a game.
- Private instruction-corpus deliverables are not applicable to this public product repository.
- The private offline documentation-app format is not applicable to a public repository; the public hosted documentation website remains required.
- The employment-document label applies only if an employment workflow is introduced.
- Quick Pack-specific items remain conditional until that tool is added.
- Display updates are currently suspended by the source contract.
