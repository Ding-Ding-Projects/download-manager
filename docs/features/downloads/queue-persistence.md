# Restore the download queue after closing the app

Accepted downloads are saved in the current user's application data so the queue can be recovered after the desktop application closes or the computer restarts. The queue file is replaced only after a complete temporary file has been written and flushed. A version marker lets the application reject data it cannot safely read; an unreadable queue remains in place and the main window reports that it could not be restored.

## What is saved

Each row retains its stable identifier, source address, referrer when supplied, file name, destination, category, expected size, scheduled time, creation time, user-visible state, and received byte count. Completed and failed rows remain in the queue. Failure text is reduced to a generic recovery message in the saved file so exception details cannot persist a source address.

The queue lives at `%LOCALAPPDATA%\DownloadManager\download-queue.json`. This file is local to the current user and is not part of application telemetry or logs.

## What happens at startup

Saved rows keep their existing order and identifiers. Queued and scheduled rows resume automatically; a transfer that was active when the previous process ended is saved as queued and can continue from its partial file. Paused rows remain paused. Canceled rows remain canceled and do not restart. Completed and failed rows remain visible without starting another transfer. Restored active rows reconnect to their individual progress windows.

## Resuming a partial file

An interrupted transfer keeps `<destination>.download-manager-part`. The next request asks the server for the remaining byte range. The application appends only when the server returns `206 Partial Content` and the reported range begins at the exact local file length. If the response does not match, the partial file is discarded and the transfer starts again from byte zero, avoiding a corrupt concatenated file.

Queue snapshots are serialized and written on accepted requests, state transitions, transfer milestones, and bounded progress intervals rather than on every network read. Before a progress snapshot, written bytes are flushed so the saved offset describes data on disk. Closing the process stops active workers without changing their state to user-canceled.

## Delivery state

The source now contains queue save, startup restore, partial-file offset recovery, response-range validation, and a visible local restore or save error. The built application, forced process interruption, server range behavior, and recovery window flow have not been verified in this change.
