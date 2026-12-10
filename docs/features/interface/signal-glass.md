# Signal glass interface

The Windows app and the documentation website share one visual direction, called Signal glass: a dark ground, a slow field of teal, sky and amber light behind it, and translucent panels on top. The design boards live in [`design/`](../../../design/README.md).

## Windows app

- **Window frame.** Every window draws its own title bar with minimize, maximize and close buttons. A maximized window stays inside the visible screen.
- **Main window.** A navigation rail holds Add download, the four queue filters with live counts, the Brother Mode card and the browser capture status. The queue panel holds the URL bar and the transfer list. Each row shows a category icon, the file and host, a progress bar coloured by state, and a state label.
- **Command palette.** `Ctrl+Shift+F` opens a palette that searches actions, settings and downloads. The `.*` toggle switches to a regular expression with a 200 ms match limit. Arrow keys move, Enter runs, Esc closes.
- **Search everywhere.** The queue header has a search field that filters by file, host, destination or category, with a `.*` regular-expression toggle; Esc clears it. Settings and the Brother Mode dialog have their own search fields. All of them share one matcher with a 200 ms limit for regular expressions.
- **Settings.** The gear button opens accent colour (teal, sky, amber, coral) and a motion switch. Both are saved in `settings.json`.
- **Notifications.** Status messages appear as non-blocking toasts in the lower right and in the footer.
- **Start dialog, progress window and Brother Mode.** All three use the same panels and controls. The progress window shows a state badge that pops when the state changes, a ring when a transfer completes and a shake when it fails. The Brother Mode dialog draws the room timeline as four segments that resize while you type.

## Motion

Motion runs only when the in-app switch is on and Windows reports that client-area animation is enabled. When either is off, entrances, ripples, shakes, the moving background and the progress sheen all stop, and every surface appears in place.

## Documentation website

The website uses the same tokens. Dark is now the default theme; light remains available. Page sections rise in on navigation, task cards lift on hover, the walkthrough meter carries a sheen, and the background drifts. All of it stops under `prefers-reduced-motion`, the Motion setting, or Low stimulation.

## Status

The source is written. A Windows build, runtime screenshots and review against the design boards have not been done yet. The Chrome extension has not been restyled.

## Startup, tray and close protection

- **Start with Windows** (on by default) adds a per-user Run entry. An installed copy starts through Squirrel's `Update.exe` so it always opens the newest version. The entry passes `--minimized`.
- **Start minimized** (on by default): a start with `--minimized` keeps the window hidden and the app in the notification area.
- **Notification-area icon.** Double-click opens the window. The menu has Open, Add link, Pause all, Resume all, Brother Mode and Exit.
- **Close protection.** With "Closing the window keeps the app running in the tray" on (the default), the close button hides the window and its progress windows, and a one-time balloon says downloads keep going. With it off, closing asks first: Minimize to tray, Exit and stop downloads, or Cancel. Exit in the tray menu always quits. Signing out or shutting down Windows is never blocked.

These are source changes; the built behavior is unverified.

## Installation moments

Installing or updating plays a full-screen moment, once per version: a confetti burst, an expanding shockwave and a check ring that traces itself, with "Download Manager is installed" (first start after setup) or "Updated to …" (first start of a new version). The browser extension quick install plays the same moment when it succeeds, and a failure moment when it does not: a red flash and shockwave, a shaking card and the reason, which stays until dismissed. Any click or key closes it; a success closes itself after a few seconds. With animations off in Settings or in Windows, the same card appears without movement.

The Deploy Assistant plays the same moments when a download machine is installed (after its health check) or when an installation fails, and follows the Windows reduced-motion setting. Runtime behavior is unverified.
