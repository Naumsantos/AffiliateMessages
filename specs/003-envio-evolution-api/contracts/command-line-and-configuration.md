# Command-Line and Configuration Contract

## CLI modes

Existing options (`--input`, `--output`, `--log`, `--model`, `--ollama-url`) remain
supported.

| Invocation | Behavior |
|---|---|
| No send-mode flag | Preserve v1 behavior: process the CSV and write `messages.txt`; do not contact Evolution API. |
| `--dry-run` | Generate/read the batch, display each planned message in order, and do not make a network request. |
| `--send` | Generate/read the batch and attempt one real send per message in order. Requires valid Evolution settings and explicit invocation. |
| `--send --dry-run` | Reject as an ambiguous invocation before making a network request. |
| `--ui --send` or `--ui --dry-run` | Reject; the existing UI mode does not start message sending. |

`--send` and `--dry-run` are boolean switches with no values. Unknown or malformed
switches fail visibly before processing. The sender does not perform automatic retries.
In `--send` mode, query the configured instance's connection state before the first
message; proceed only for `open`. A failed or non-open preflight blocks the batch.

## Configuration

Non-secret values live in `src/AffiliateMessages/appsettings.json`:

| Setting | Default | Validation |
|---|---|---|
| `Evolution:ApiBaseUrl` | `http://localhost:8080` | Absolute URI required for live send. |
| `Evolution:InstanceName` | Empty | Required for live send. |
| `Evolution:GroupId` | Empty | Required for live send; treated as opaque. |
| `Evolution:MinDelaySeconds` | `10` | Integer >= 10. |
| `Evolution:MaxDelaySeconds` | `15` | Integer >= minimum. |
| `Evolution:SendLogPath` | `send-log.txt` | Local output path. |
| `Evolution:FailedMessagesPath` | `failed-messages.txt` | Local output path. |

The API key is never stored in committed `appsettings.json`, CLI arguments, logs, or the
failure file. Load it only from .NET user-secrets (`Evolution:ApiKey`) or the environment
variable `Evolution__ApiKey`. The generic command-line configuration provider must not
be allowed to supply or override this key. Add a `UserSecretsId` to the existing
executable project to enable user-secrets. If both approved sources are present, the
environment variable takes precedence. Missing credentials block `--send` before the
first request but do not block legacy or dry-run modes.

The target API contract is Evolution API `2.3.7`. The random delay is selected in whole
seconds from the inclusive configured range. The first message sends immediately; a
delay is applied after each attempt before the next message, including after a failure,
and no delay is needed after the last item.
