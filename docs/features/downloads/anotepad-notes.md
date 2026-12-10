# Download a public Anotepad note

## User task

Paste a public `https://anotepad.com/notes/<id>` address into the WPF queue or capture it from the extension. The Start Download dialog uses `<id>.txt` as the suggested filename and places it in the Documents category by default. The destination remains editable before the item enters the queue.

After acceptance, the Anotepad hoster plugin fetches the note page, extracts its plain-text or rich-text content, and supplies UTF-8 text to the existing transfer pipeline. The accepted item keeps its original note URL as its source and uses the destination selected in the dialog. Its ordinary per-item progress window reports the transfer.

## Supported behavior

- Matches public note URLs on `anotepad.com` and `www.anotepad.com`.
- Uses the existing queue, retry, destination, and per-item progress behavior.
- Converts common HTML line breaks and links to readable text before saving.
- Stops parsing after 2 MiB of page content.
- Leaves other HTTP and HTTPS addresses on the generic transfer path.

## Limits and failure modes

- Private or deleted notes return an unavailable result. Password entry is not implemented.
- Embedded URLs are retained in the text output; the JDownloader crawler behavior that adds each embedded URL to the queue is not ported.
- The parser recognizes the public note's `plaintext` and `richtext` blocks. A changed page structure that contains no readable block fails rather than saving the full page as a text note.
- This is a partial port of the JDownloader `AnotepadCom` hoster behavior. It does not complete the associated decrypter plugin or the wider paste-site plugin family.

## Security

The plugin only issues an HTTP or HTTPS request to the user-supplied Anotepad note address. It does not store credentials, submit a password, execute page scripts, or crawl embedded links.

## Source and verification

The behavior is derived from `AnotepadCom` and `AnotepadComCrawler` in the pinned JDownloader SVN revision `54297`; their upstream Java files and license notices remain under `vendor/jdownloader/`. The WPF app, native host, and local Squirrel package compiled on `712230cda61a30d1f9bc5e84e6cd5254a98113e6`. Runtime flows and tests were not run under the current user direction.
