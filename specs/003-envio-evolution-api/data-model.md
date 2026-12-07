# Data Model: Message Sending Batch

This feature uses transient in-memory batch data and local files only. It adds no
database or long-lived remote history.

## OutboundBatch

Represents the ordered messages read from the generated message file for one run.

| Field | Type | Rules |
|---|---|---|
| RunId | string | Unique per execution; used to correlate the summary and log. |
| SourcePath | string | Full path of the message file read for the run. |
| Destination | string | Configured group identifier; required for a live send. |
| Mode | enum | `Legacy`, `DryRun`, or `Send`. |
| Messages | ordered list of OutboundMessage | Empty input is rejected before any send. |
| SessionState | enum? | For live sends, values are `open`, `close`, or `connecting`; absent if unavailable or for legacy/dry-run modes. Only `open` permits message attempts. |
| StartedAtUtc | datetime | Set when the run begins. |
| CompletedAtUtc | datetime? | Set when the run completes or is cancelled. |
| Status | enum | `Completed`, `CompletedWithFailures`, `Cancelled`, or `Rejected`. |

## OutboundMessage

One non-empty message segment from the source file.

| Field | Type | Rules |
|---|---|---|
| Sequence | integer | 1-based position in source order; unique within the batch. |
| Text | string | Original message body; non-empty; preserves embedded line breaks and URL. |

The divider line `====================` separates entries and is not part of `Text`.
Blank segments are ignored; valid messages are never reordered.

## SendAttempt

The result of simulating or attempting one message.

| Field | Type | Rules |
|---|---|---|
| Sequence | integer | References the corresponding OutboundMessage. |
| StartedAtUtc | datetime? | Captured before simulation or HTTP send; absent for messages not attempted. |
| CompletedAtUtc | datetime | Captured after a result is known. |
| Status | enum | `Simulated`, `AcceptedByApi`, `Failed`, or `NotProcessed`. |
| FailureReason | string? | Sanitized status or transport failure; never includes API key. |
| RemoteMessageId | string? | Set when returned by the Evolution API response. |

State transitions are `Pending -> Simulated`, `Pending -> AcceptedByApi`, or
`Pending -> Failed`. A batch blocked by session preflight or cancelled during sending
transitions all remaining `Pending` entries to `NotProcessed`. A successful HTTP
response means accepted by the API, not confirmed delivered or read by the group.
Failed sends are not retried automatically. A timeout is recorded as a failure even
though the remote outcome may be uncertain.

## SendConfiguration

Runtime settings loaded from `appsettings.json` plus allowed secret providers.

| Field | Type | Rules |
|---|---|---|
| ApiBaseUrl | URI | Required for live sends; must be an absolute URI. |
| InstanceName | string | Required for live sends. |
| GroupId | string | Required for live sends; opaque Evolution recipient value. |
| ApiKey | secret string | Required only for live sends; sourced only from .NET user-secrets or `Evolution__ApiKey` environment variable. |
| MinDelaySeconds | integer | Required; minimum is 10 seconds. |
| MaxDelaySeconds | integer | Required; must be greater than or equal to the minimum. |
| SendLogPath | string | Local per-run result log path. |
| FailedMessagesPath | string | Local file for failed message bodies in source order. |

## Local results

- The send log records one result per message, including sequence, status, timestamp,
  and a sanitized failure reason where applicable.
- For live sends, the failed-messages file contains message bodies without confirmed API
  acceptance, including unprocessed messages when preflight blocks the batch, separated
  by the configured divider. Dry-run and legacy modes leave this file empty.
- Files contain no API key. A timeout can represent an uncertain remote outcome; the
  user must verify such messages before manually reprocessing them.
