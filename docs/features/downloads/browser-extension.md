# Browser extension

The Chrome extension sends browser downloads to the app through Chrome's native messaging.

## In every release

Each release carries `DownloadManagerCapture.crx` beside `Setup.exe`. The release workflow packs it with `scripts/pack-crx.py`, which writes Chrome's CRX3 format: the RSA public key, a SHA-256 signature, and the ZIP of the `extension` folder. The same public key is written into the bundled extension's `manifest.json` (`key`), so a CRX and an unpacked copy of the same build share one extension ID. The release notes state the ID.

The ID only stays the same from release to release when the `EXTENSION_CRX_KEY` repository secret holds the signing key. Run `scripts/new-extension-key.ps1` once, with the GitHub CLI signed in and OpenSSL on PATH, to create it; the private key goes straight into the secret and is never stored in the repository. Until then each release signs with a one-off key, and the notes say the ID will change.

## Quick install in the app

**Install browser extension** under Browser capture in the side rail (or "Install the browser extension" in the command palette) does the setup in one click:

1. Registers the native messaging host for Chrome, Edge and Brave for the current Windows user, allowing only the bundled extension's ID.
2. Copies the extension to `%LOCALAPPDATA%\DownloadManager\BrowserExtension`, a folder that stays put when the app updates.
3. Copies that folder path to the clipboard and offers to open the browser's extensions page.

Chrome and Edge on Windows do not install CRX files from outside their web stores, so the last step is the user's: turn on Developer mode, choose **Load unpacked**, and paste the folder path. The dialog lists these steps and can open the folder.

A build without a pinned extension ID, such as a local `build.bat` build, says so instead of registering a host for the wrong ID. Runtime behavior is unverified.
