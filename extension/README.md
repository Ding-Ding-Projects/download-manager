# Chrome extension

The extension pauses new Chrome downloads and asks the desktop manager to show its Start Download dialog. The desktop manager owns the transfer only after the person accepts. Canceling the dialog leaves its queue unchanged and cancels the paused Chrome copy. If the native connection fails, the extension resumes the Chrome download so the file is not silently lost.

## Local installation

1. Build and install the desktop manager so the native messaging host is registered.
2. Open `chrome://extensions` in Chrome and enable Developer mode.
3. Choose **Load unpacked** and select this `extension` directory.
4. Start the desktop manager, then open the extension popup to read its connection state.

The browser action also offers a manual request for the active HTTP or HTTPS page. That request still waits for confirmation in the desktop manager.

## Capture behavior

The extension listens for Chrome download creation, pauses the browser item, and sends its URL, suggested filename, media type, referrer, and known size through the registered native messaging host. An accepted response cancels Chrome's paused copy because the desktop manager now owns the transfer. A canceled response cancels that captured copy without creating a manager queue entry. An unavailable host causes Chrome to resume the original download and reports that fallback state in the extension popup or notification.

The extension does not read page content or inject scripts. Download URLs may contain temporary authorization data supplied by the source site. They are passed locally to the desktop manager and are not written to extension logs or storage.

## Current scope

This extension supplies browser capture and user confirmation hand-off. It does not yet provide the broader account, crawler, hoster-plugin, archive extraction, link-checking, or remote-control capabilities listed in the project feature inventory.
