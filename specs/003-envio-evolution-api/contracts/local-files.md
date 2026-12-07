# Local File Contract

## Message input

- Read the configured output file (default `messages.txt`) after existing message
  generation completes.
- Split entries on a line that exactly equals `====================`.
- Exclude the divider from each message body and ignore empty segments.
- Preserve source order, message text, URLs, and embedded line breaks.
- Reject a missing, unreadable, or empty message file before sending.

## Send log

The configured send log (default `send-log.txt`) contains one UTF-8 JSON Lines record
for each message in the run, ordered by source sequence. Each record has `runId`,
`timestampUtc`, 1-based `sequence`, `status` (`SIMULATED`, `ACCEPTED_BY_API`, `FAILED`,
or `NOT_PROCESSED`), and `failureReason` (null or a sanitized reason). Legacy mode does
not write a send log. `ACCEPTED_BY_API` does not confirm delivery or read status. The
log must not contain credentials.

## Failed messages

For a live send, the configured failed-message file (default `failed-messages.txt`)
contains message bodies without confirmed API acceptance, including unprocessed
messages when preflight blocks the batch. Entries remain in source order and use the
same divider as `messages.txt`, allowing manual review and reprocessing. It is empty
when every message is accepted. Legacy and dry-run modes leave it empty. It does not
contain API error credentials or other secrets.

A timeout may have an uncertain remote outcome. The failed body is still recorded, but
the user must verify whether it reached the group before manually resending it.
