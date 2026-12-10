# Download a public Paste2Org paste

## User task

Paste a public `https://paste2.org/<id>` address into the WPF queue or capture it from the extension. The Start Download dialog suggests `paste2-<id>.txt` and places it in the Documents category by default. The destination remains editable before the item enters the queue.

After acceptance, the Paste2Org hoster plugin fetches the page, extracts the highlighted code block, joins the line values, and supplies UTF-8 text to the existing transfer pipeline. The accepted item keeps the paste URL as its source and uses the destination selected in the dialog.

## Supported behavior

- Matches public paste URLs on `paste2.org` and `www.paste2.org`.
- Saves the public code block as a text download through the normal queue.
- Keeps the source URL, selected destination, retry handling, and per-item progress behavior.
- Leaves other HTTP and HTTPS addresses on the generic transfer path.

## Limits and failure modes

- Private or deleted pastes are unavailable. Password handling is not implemented.
- Embedded URLs are retained in the text; the JDownloader crawler behavior that adds each URL as a separate queue item is not ported.
- The parser expects the public highlighted code block. A changed page structure without that block fails rather than saving the full page.
- This is a partial port of the JDownloader `Paste2Org` hoster behavior. It does not complete the associated decrypter plugin or the wider paste-site plugin family.

## Security

The plugin requests only the user-supplied Paste2Org page. It does not store credentials, submit a password, execute page scripts, or crawl embedded links.

## Source and verification

The behavior is derived from `Paste2Org` and `Paste2OrgCrawler` in the pinned JDownloader SVN revision `54297`; their upstream Java files and license notices remain under `vendor/jdownloader/`. `build-installer.bat /s /no-publish` compiled and packaged this source successfully on `4357009`. Runtime behavior remains unverified.
