# Multi-connection downloads

## When parallel transfer is used

For a transfer with a known representation length greater than one byte, the manager first requests a one-byte range. It uses at most four connections only when the server confirms an exact byte-range response and stable representation metadata. A server that ignores ranges, returns a malformed range, changes its validator, redirects inconsistently, or stops providing exact range metadata uses the existing single-connection transfer path.

The transfer accepts a segment only when the response is `206 Partial Content`, its `Content-Range` exactly matches the requested start, end, and total, its body has the expected length, and the final response URI and validators match the probe. Compression is disabled for these requests so byte offsets continue to describe the received representation.

## Recovery and destination safety

Each download has an identity-specific manifest and part files beside its destination. The manifest records the download identity, source, final response URI, representation length, validators, and range count. A later attempt reuses part files only when the newly probed representation produces the same manifest. An unreadable, mismatched, or missing manifest is reported without removing unrecognized files.

The final file is assembled in range order into a separate temporary file. Every part must have its exact expected length, and the assembled length must equal the probed total. The destination is replaced only after the complete assembly is flushed. Interrupted transfers retain their matching part files for a later attempt.

If a range response becomes inconsistent while running, the parallel attempt stops, its known task-owned segment files are removed, and the existing single-connection recovery path is used. A write failure or cancellation does not replace the destination.

## Progress, scheduling, and Brother Mode

The existing per-download progress window remains the reporting surface. Received bytes aggregate the range parts once, including bytes recovered from matching part files. The rate and remaining-time estimate use that aggregate. The shared total remains unknown until the range probe establishes a length.

All segment writes pass through one per-download accounting point. Brother Mode evaluates its speed limit against aggregate bytes, so adding connections does not multiply the configured cap. The download still occupies one queue slot; its segment requests do not create additional queue entries.

## Delivery state and source baseline

The official JDownloader source exposes per-download chunk controls and a global maximum-chunks setting. This implementation is a bounded source-derived capability slice: it uses a fixed maximum of four, supports HTTP range downloads and part recovery, and does not implement the wider plugin, per-host, per-download chunk policy, or full JDownloader parity.

This lane changes source and documentation only. The built application, interruption and resume behavior, server compatibility fallback, aggregate rate cap, and progress-window behavior have not been verified here.

## Chunk progress in the interface

The transfer exposes each range's completion as `DownloadItem.ChunkProgress`, updated at most every half second and once more before assembly. The queue row shows one thin bar per chunk under the main progress bar, and the progress window lists every chunk with its percentage and how many have finished. A single-connection transfer clears the list, so neither surface shows chunks. This display is source-only; it has not been seen in a built application.
