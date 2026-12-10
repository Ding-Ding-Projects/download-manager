# Setup, tour, notifications and changelog

## First-run setup

A fresh install opens a six-step setup a moment after the welcome animation. Each step does its work when you press **Next** and shows the result:

1. **Welcome.**
2. **Download folder.** The folder is created and a test file is written and removed, so a folder you cannot write to is caught now, not on the first download.
3. **Browser extension** (optional). Registers the extension for Chrome, Edge and Brave and opens the browser's extensions page.
4. **Startup** (optional). Start with Windows, start in the notification area, keep running when the window closes.
5. **Speed** (optional). Downloads at the same time and a speed cap for the whole PC.
6. **Summary.** Lists what was set, with a box to start the tour.

The header shows *Step N of 6* and a progress bar. Optional steps have **Skip this step**. Closing the window, or pressing Esc, keeps the current step; setup continues there next time. Run it again from **Settings › About and help › Run setup again** or by searching for *setup* with Ctrl+Shift+F.

## Take a tour

The tour dims the window except for the real control it is explaining, draws a ring around it and puts a card beside it with *Step N of M*, **Back**, **Skip this step**, **Next** and a close button. The arrow keys and Page Up or Page Down move between steps, Esc closes it, and each step is announced to screen readers. The ring's pulse follows the animation setting. Start it after setup, from **Settings › About and help › Take a tour**, or by searching for *tour*.

## Notifications

Every message the app shows is kept, newest first, up to 500 messages, in `%LOCALAPPDATA%\DownloadManager\notifications.json`.

- Information and success messages fade after a few seconds.
- Warnings and problems have a coloured edge and stay until you dismiss them.
- The bell in the title bar shows how many messages you have not seen.
- The history window has search (plain or regular expression), filters for each kind, **Select all shown**, **Dismiss selected** (also the Delete key) and **Copy**.

## Version and changelog

The title bar shows the running version and when its source was last changed, with the time zone and UTC offset, for example *Version 1.0.60 · updated 2026-12-10 14:02:11 GMT Standard Time (UTC+00:00)*. Release builds stamp this from the commit they were built from; a local build says the information is unavailable.

**Settings › About and help › View changelog** lists every released version with its changes. Each change has a category and a short commit ID that opens the commit on GitHub. Search by text or regular expression, limit the dates by typing them or picking them, and copy or export (Markdown, JSON or CSV) exactly what is shown. The release workflow builds the changelog from tagged history with `scripts/generate-changelog.py`.

## Super confirmation

Actions that throw work away ask for more than a click. A panel opens beside the button you pressed and names exactly what will be lost:

1. Turn **Key 1** and **Key 2**. They are separate buttons; either can be turned back.
2. The slider unlocks. Slide it all the way to the right. Letting go early springs it back and nothing happens.
3. A short animation confirms, and the action runs.

**Emergency exit** or Esc cancels at any point, and focus returns to the button you started from. The gate guards **Delete file from disk…** in the queue menu (Shift+Delete; files go to the Recycle Bin), **Clear list** in the LinkGrabber, and dismissing more than one notification at once.

## Settings history, export and import

Every settings change is kept on this PC in `%LOCALAPPDATA%\DownloadManager\settings-history.json` (newest first, up to 1,000 changes), with the time, the setting, and its value before and after. Open it from **Settings › About and help › Settings history…** or the command palette.

- Search names and values, as plain text or with the regex builder.
- Select one change and press **Restore the earlier value** to put that setting back. The restore is recorded too, so it can be undone the same way.
- **Export…** saves the shown changes as CSV or JSON. **Remove from history** deletes entries behind the super confirmation; your settings do not change.
- Accounts and proxies hold encrypted secrets, so their changes are recorded without values and cannot be restored from here.

**Export settings…** saves every setting except accounts and proxies to a JSON file. **Import settings…** reads such a file, lists which settings would change, and replaces them only after the super confirmation. Accounts, proxies and this PC's first-run markers are never imported.

## Setting explanations

Every heading in Settings has a small ⓘ button. Click it, or focus it and press Enter or Space, for a short card that says what the settings do, the default, an example, and anything to watch out for. Esc closes the card. Screen readers read the same explanation as the button's help text.

The settings search looks through these explanations too, so typing *overnight* finds the scheduler and *password* finds archive extraction. The search has the `.*` switch and its own regex builder.
