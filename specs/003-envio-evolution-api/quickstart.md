# Quickstart: Validate Message Sending

## Prerequisites

- .NET 8 SDK and the existing `AffiliateMessages` project.
- A local Ollama instance and model as described in the repository README.
- For live-send validation only: a configured Evolution API instance using a
  WhatsApp Web/Baileys session on Evolution API 2.3.7, a test group, instance name,
  group identifier, and API key.

## Configure a safe test target

1. Set the non-secret `Evolution` settings in
   `src/AffiliateMessages/appsettings.json`. Use a test group, not a production group.
2. Provide `Evolution__ApiKey` as an environment variable. For a temporary PowerShell
   session:

   ```powershell
   $env:Evolution__ApiKey = "<test-instance-api-key>"
   ```

   Alternatively, set the key in the local .NET user-secrets store:

   ```powershell
   dotnet user-secrets set "Evolution:ApiKey" "<test-instance-api-key>" `
     --project .\src\AffiliateMessages\AffiliateMessages.csproj
   ```

   The implementation adds a `UserSecretsId` to the existing project. Never put the
   key in committed settings or CLI arguments.

3. Keep the minimum delay at or above 10 seconds and ensure the maximum is no lower
   than the minimum. Do not add a credential to tracked files.
4. Before sending, the session preflight must return state `open`; a closed or connecting
   session blocks the whole batch without message attempts.

## Validate dry-run without sending

```powershell
dotnet run --project .\src\AffiliateMessages\AffiliateMessages.csproj -- `
  --input ".\produtos.csv" --output ".\messages.txt" --dry-run
```

Expected: normal message generation completes, then the intended messages and order are
shown. No Evolution API request is made. The send log contains one `SIMULATED` JSON
record per message, a Portuguese summary is printed, and the failed-message file is
cleared.

## Validate legacy behavior

```powershell
dotnet run --project .\src\AffiliateMessages\AffiliateMessages.csproj -- `
  --input ".\produtos.csv"
```

Expected: the v1 CSV-to-`messages.txt` behavior is preserved and no outbound message is
sent. Any stale failed-message output is cleared.

## Run automated tests

```powershell
dotnet test .\tests\AffiliateMessages.Tests\AffiliateMessages.Tests.csproj
```

Expected: xUnit tests verify message order, min/max delay selection, failure isolation,
open/disconnected/invalid session preflight behavior, no automatic retries,
`linkPreview: true`, API-key header handling, and zero network requests in dry-run.
Fakes must not wait for real time.

## Live smoke test

Only after reviewing the dry-run output, send a small batch to a non-production test
group:

```powershell
dotnet run --project .\src\AffiliateMessages\AffiliateMessages.csproj -- `
  --input ".\produtos-teste.csv" --output ".\messages-teste.txt" --send
```

Confirm that the Evolution API 2.3.7 instance accepts the configured group identifier
in the `number` field, each message is accepted once and in source order, and the
configured delay is respected. The log must say `ACCEPTED_BY_API`, not delivered.
Check the per-message JSON log, Portuguese summary, and failed-message file. A timeout
may be ambiguous; verify the group before manually retrying any failed body. If the
batch is cancelled with Ctrl+C, completed outcomes are retained and remaining messages
are recorded as not processed.

## Negative checks

- Running with neither `--send` nor `--dry-run` must not contact Evolution API.
- Running with both flags must fail before making any request.
- Missing API key, instance, group, invalid delay range, or unavailable input must block
  live sending before the first message attempt.
- A session state other than `open`, or a failed/invalid preflight response, must block
  live sending before any message request.
- A failed preflight records every message as not processed in the run log and writes
  all message bodies to the live run's failed-message file in source order. Dry-run
  leaves the failed-message file empty.
- A failed message must be recorded and later messages must still be attempted after
  the required delay.
