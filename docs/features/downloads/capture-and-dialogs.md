# Capture a browser download

## Review the transfer first

When Chrome detects a new download, the extension should pause the browser's duplicate transfer and send its URL and available metadata to the desktop application. The desktop application must show an always-on-top **Start Download** dialog before it starts the manager transfer.

The dialog shows the file name, source URL, detected category, category-derived default destination, and the complete editable destination path. The user can choose **Download**, **Download later**, or **Cancel**. Choosing **Download** adds that exact URL and destination to the manager queue. Choosing **Download later** adds the same item with its selected schedule. Choosing **Cancel** closes the dialog and leaves the manager queue unchanged.

## Follow one transfer

Each accepted transfer opens its own always-on-top progress window, separate from the main queue. It shows the exact file name, source, destination, received and expected bytes, current rate, and estimated time remaining only when the size and rate make an estimate possible. The window offers pause, resume, and cancel actions and shows real failure or completion details.

## Current delivery state

The extension source pauses new Chrome items and sends capture metadata to the native host. The WPF source contains the always-on-top Start Download and per-transfer progress windows. The combined runtime flow, browser interception timing, exact-item handoff, and Cancel behavior remain unverified until the extension and desktop application are run together.
