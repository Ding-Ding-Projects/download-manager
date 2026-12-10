# Retry temporary download failures

The download manager makes at most four attempts for one transfer. It retries connection failures, request timeouts, interrupted response reads, and HTTP `408`, `429`, `500`, `502`, `503`, or `504` responses. Other HTTP failures, including permanent client errors such as `400`, `401`, `403`, `404`, and `410`, are reported without a retry.

## Backoff and server guidance

Retries wait for one, two, then four seconds by default, with an exponential delay capped at 30 seconds. A valid `Retry-After` delta or HTTP date is used when it is positive and no greater than 30 seconds. A malformed, expired, or excessive value is ignored and the bounded exponential delay is used instead. The attempt limit and delay cap prevent a transfer from waiting indefinitely.

## Pause, cancel, and queue behavior

The per-download progress window shows a retry status while the transfer waits. The download continues to occupy one queue slot, so retries do not increase queue concurrency. The wait checks pause and cancellation frequently: pausing preserves the paused state until resumed, and user cancellation stops the wait and remains terminal. A scheduled download does not begin its first attempt before its scheduled time.

## Partial data and transfer limits

The retry path reuses the existing single-connection partial file or validated segmented manifest and part files. It does not reset valid segment ranges because a request failed temporarily. The destination is replaced only after a complete response has been received, or after all segments have been assembled and their lengths validated. All writes continue through the existing per-download Brother Mode accounting, so retry attempts and segments do not multiply the configured transfer limit.

Queue persistence continues to store only a generic failure message for failed rows. User-visible network errors omit request and referrer values; the retry status is transient progress text and is not stored in the queue snapshot.

## Delivery state

The retry policy and progress status are implemented in source. Runtime behavior, server-specific `Retry-After` handling, resumed range integrity, pause and cancellation during waits, and aggregate Brother Mode behavior have not been verified in a built application.
