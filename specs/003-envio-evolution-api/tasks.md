---
description: "Implementation tasks for Evolution API message sending"
---

# Tasks: Envio de mensagens via Evolution API

**Input**: Design documents from `specs/003-envio-evolution-api/`

**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/`

**Tests**: xUnit tests are included as requested, using a fake `HttpMessageHandler` and
injected delay/random sources; no test waits for real time.

**Organization**: Tasks are grouped by user story so each increment can be implemented
and verified independently.

## Phase 1: Setup

**Purpose**: Prepare the existing executable and safe, non-secret defaults.

- [X] T001 [P] Initialize .NET user-secrets for the existing executable by adding a `UserSecretsId` to `src/AffiliateMessages/AffiliateMessages.csproj`; do not add a credential or create another project.
- [X] T002 [P] Add the non-secret `Evolution` defaults to `src/AffiliateMessages/appsettings.json`: API base URL `http://localhost:8080`, empty instance and group IDs, delay defaults 10 and 15 seconds, and local send-log and failed-message paths; do not add an API key.

## Phase 2: Foundational

**Purpose**: Create the shared message/result contracts and test support required by both stories.

- [X] T003 [P] Create `OutboundBatch` and `OutboundMessage` in `src/AffiliateMessages/Models/OutboundBatch.cs` and `src/AffiliateMessages/Models/OutboundMessage.cs`; preserve these constraints: `RunId` is unique per execution; `SourcePath` is the full source path; `Destination` is required for a live send; `Mode` is `Legacy`, `DryRun`, or `Send`; empty input is rejected before sending; live `SessionState` is `open`, `close`, or `connecting`, absent if unavailable or for legacy/dry-run, and only `open` permits attempts; `StartedAtUtc` is set when a run begins; nullable `CompletedAtUtc` is set when the run completes or is cancelled; batch status is `Completed`, `CompletedWithFailures`, `Cancelled`, or `Rejected`; message sequence is 1-based and unique; message text is non-empty and preserves embedded line breaks and URLs; the exact divider `====================` is excluded and empty segments are ignored.
- [X] T004 [P] Create the per-message outcome model in `src/AffiliateMessages/Models/SendAttempt.cs` with statuses `Simulated`, `AcceptedByApi`, `Failed`, and `NotProcessed`; `Sequence` references its `OutboundMessage`; nullable `StartedAtUtc` is captured before simulation/send and absent for messages not attempted; `CompletedAtUtc` is set when the result is known; `FailureReason` is a sanitized status/transport failure and never includes the API key; `RemoteMessageId` is optional.
- [X] T005 Define `IMessageSender`, `IDelayProvider`, and `IRandomSource` in `src/AffiliateMessages/Services/IMessageSender.cs`, `src/AffiliateMessages/Services/IDelayProvider.cs`, and `src/AffiliateMessages/Services/IRandomSource.cs`; expose cancellation and deterministic delay/random seams without adding a sender SDK or another application project.
- [X] T006 [P] Add a reusable fake `HttpMessageHandler` that records requests and returns scripted responses in `tests/AffiliateMessages.Tests/Support/FakeHttpMessageHandler.cs`.

**Checkpoint**: Shared contracts and fakes are ready; story tests can now be authored before behavior implementations.

## Phase 3: User Story 1 - Enviar um lote ao grupo com segurança (Priority: P1) 🎯 MVP

**Goal**: Preserve legacy behavior while enabling explicit dry-run and sequential live sending with a preflight check and mandatory rate limit.

**Independent Test**: Given multiple source messages, prove exact order and text preservation; dry-run produces the intended destination/order/text with no API request; live mode sends only after an `open` preflight, with attempt starts separated by the configured delay.

### Tests for User Story 1

> Write these tests first and confirm they fail before implementing the corresponding behavior.

- [X] T007 [P] [US1] Add `EvolutionOptionsTests` and `SendModeOptionsTests` in `tests/AffiliateMessages.Tests/Configuration/EvolutionOptionsTests.cs` and `tests/AffiliateMessages.Tests/Configuration/SendModeOptionsTests.cs`; cover absolute API URL, instance/group/API key required only for live send, minimum delay >= 10 seconds, maximum >= minimum, defaults 10-15, `--send`/`--dry-run` mutual exclusion, rejection of send flags with `--ui`, and API-key acceptance only from user-secrets or `Evolution__ApiKey`, never CLI arguments.
- [X] T008 [P] [US1] Add `MessageFileReaderTests` in `tests/AffiliateMessages.Tests/Services/MessageFileReaderTests.cs`; cover exact divider splitting, ignored empty segments, source order, original text/URLs/line breaks without monetary recalculation, and rejection of missing, unreadable, or empty input before sending.
- [X] T009 [P] [US1] Add `EvolutionSenderTests` in `tests/AffiliateMessages.Tests/Services/EvolutionSenderTests.cs` using `FakeHttpMessageHandler`; verify the 2.3.7 connection-state GET and `instance.state == "open"` gate, blocked states and malformed/failed preflight, `apikey` authentication, exact text payload with `linkPreview: true`, and API acceptance semantics without exposing credentials.
- [X] T010 [P] [US1] Add deterministic ordering and rate-limit tests in `tests/AffiliateMessages.Tests/Services/BatchSenderTests.cs`; verify sequential order, inclusive configured jitter selection, minimum 10-second constraint, first attempt without delay, delay before each later attempt including after a failed attempt, and no delay after the last item.
- [X] T011 [P] [US1] Add `DryRunSenderTests` in `tests/AffiliateMessages.Tests/Services/DryRunSenderTests.cs`; verify destination, sequence, and exact text are shown in source order and each outcome is `Simulated` without invoking an HTTP sender.

### Implementation for User Story 1

- [X] T012 [P] [US1] Implement `EvolutionOptions`, `SendModeOptions`, and `EvolutionConfigurationLoader` in `src/AffiliateMessages/Configuration/EvolutionOptions.cs`, `src/AffiliateMessages/Configuration/SendModeOptions.cs`, and `src/AffiliateMessages/Configuration/EvolutionConfigurationLoader.cs`; require `ApiBaseUrl` only for live send and validate it as an absolute URI when set; require `InstanceName`, `GroupId`, and `ApiKey` only for live send; enforce delay defaults 10 and 15 seconds with integer minimum >= 10 and integer maximum >= minimum; keep send-log/failed-message paths local; and load the API key only from user-secrets or `Evolution__ApiKey`, with environment precedence and no command-line override.
- [X] T013 [P] [US1] Implement `MessageFileReader` in `src/AffiliateMessages/Services/MessageFileReader.cs`; split only on a line exactly equal to `====================`, exclude the divider, ignore empty segments, preserve order and original message text, and reject missing, unreadable, or empty input before any send.
- [X] T014 [P] [US1] Implement `EvolutionSender` in `src/AffiliateMessages/Services/EvolutionSender.cs`; use the shared `HttpClient` and expose a preflight operation called exactly once per live batch before `BatchSender` starts; query `GET /instance/connectionState/{InstanceName}` and permit sending only for `instance.state == "open"`, then post each unchanged body to `/message/sendText/{InstanceName}` with `number`, `textMessage.text`, `linkPreview: true`, and the `apikey` header; record successful API responses as `AcceptedByApi`, never as delivery/read confirmation, sanitize errors, and do not retry.
- [X] T015 [P] [US1] Implement `DryRunSender` in `src/AffiliateMessages/Services/DryRunSender.cs`; display the configured destination, 1-based sequence, and exact message body in Portuguese and return `Simulated` outcomes without making network requests.
- [X] T016 [P] [US1] Implement `BatchSender` in `src/AffiliateMessages/Services/BatchSender.cs`; process messages sequentially using injected random and delay providers, select whole-second jitter within the inclusive configured range, enforce the minimum interval between attempt starts, delay after failures but not after the last message, and isolate message exceptions without automatic retries.
- [X] T017 [US1] Integrate mode parsing, configuration validation, message reading, preflight, and sender selection in `src/AffiliateMessages/Program.cs`; preserve v1 behavior with neither flag, reject `--send --dry-run` before any Evolution request, reject sending in `--ui` mode, make `--dry-run` network-free, invoke the Evolution preflight exactly once before the live batch, and block live sending before the first message if preflight or configuration is invalid.

**Checkpoint**: User Story 1 can be tested independently with deterministic fakes; the existing UI and no-flag workflow remain unchanged.

## Phase 4: User Story 2 - Conferir o resultado do lote (Priority: P2)

**Goal**: Persist each message outcome, summarize the run accurately, and write only unconfirmed live-send messages to the manual-reprocessing file.

**Independent Test**: Feed accepted, failed, and not-processed outcomes to the result writers; verify one ordered log record per message, correct totals, and a failure file containing exactly unconfirmed live-send bodies while making no delivery/read claim.

### Tests for User Story 2

> Write these tests first and confirm they fail before implementing the corresponding writers.

- [X] T018 [P] [US2] Add `SendResultWriterTests` in `tests/AffiliateMessages.Tests/Services/SendResultWriterTests.cs`; verify UTF-8 per-message records with run ID, timestamp, 1-based sequence, `SIMULATED`/`ACCEPTED_BY_API`/`FAILED`/`NOT_PROCESSED` status, sanitized reason, no credentials, and source-ordered failure bodies excluding accepted messages; dry-run and legacy outputs must leave the failed-message file empty.
- [X] T019 [P] [US2] Add `SendSummaryReporterTests` in `tests/AffiliateMessages.Tests/Services/SendSummaryReporterTests.cs`; verify accepted/failure/not-processed totals and Portuguese output that does not claim delivery or read status.

### Implementation for User Story 2

- [X] T020 [P] [US2] Implement `SendResultWriter` in `src/AffiliateMessages/Services/SendResultWriter.cs`; write one UTF-8 result record per message without credentials, preserve source order, write only failed or not-processed bodies for live sends using the message divider, exclude `AcceptedByApi`, and leave the failure file empty for legacy/dry-run or when no live-send messages remain unconfirmed.
- [X] T021 [P] [US2] Implement `SendSummaryReporter` in `src/AffiliateMessages/Services/SendSummaryReporter.cs`; report accepted-by-API, failed, not-processed, and simulated counts in Portuguese without claiming recipient delivery or reading.
- [X] T022 [US2] Integrate per-run logging, summary output, and failed-message-file handling in `src/AffiliateMessages/Program.cs`; on a blocked preflight mark every live message `NotProcessed` and include them in the failed-message file, preserve completed results on cancellation, clear stale failure output for legacy/dry-run or an all-accepted live run, and never retry timeout/5xx outcomes.

**Checkpoint**: User Story 2 is independently verifiable using scripted outcomes and does not require a live Evolution session.

## Phase 5: Polish & Cross-Cutting Concerns

**Purpose**: Verify the full implementation, update the operator guide, and perform a safe live compatibility check.

- [X] T023 [P] Update `specs/003-envio-evolution-api/quickstart.md` to match the implemented CLI, user-secrets/environment setup, result files, preflight failures, and deterministic test command.
- [X] T024 Run `dotnet test .\tests\AffiliateMessages.Tests\AffiliateMessages.Tests.csproj` and `dotnet build .\AffiliateMessages.slnx`; resolve regressions while preserving v1 behavior and the dry-run/rate-limit safeguards in `tests/AffiliateMessages.Tests/` and `src/AffiliateMessages/`.
- [ ] T025 Execute the live smoke test documented in `specs/003-envio-evolution-api/quickstart.md` only against Evolution API 2.3.7 and a non-production group; verify group-identifier acceptance, source order, configured delay, and `ACCEPTED_BY_API` logging, and manually verify any timeout before reprocessing.

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies; T001 and T002 can run in parallel.
- **Foundational (Phase 2)**: Depends on Setup. T003 and T004 are independent; T005 uses the outcome model from T004; T006 can run alongside T003-T005.
- **User Story 1 (Phase 3)**: Depends on the foundation. Tests T007-T011 can run in parallel; implementation starts only after those tests are written. T012-T016 can be split by file after their shared contracts are ready; T017 integrates them and runs after all five.
- **User Story 2 (Phase 4)**: Depends on User Story 1 because it consumes the sender outcomes and batch result. T018 and T019 can run in parallel before T020-T021; T022 integrates the writers and reporter after both implementations.
- **Polish (Phase 5)**: Depends on both stories. Complete tests/build before the non-production live smoke test.

### User Story Dependencies

- **User Story 1 (P1)**: Starts after Setup and Foundational; no dependency on another user story.
- **User Story 2 (P2)**: Starts after User Story 1; it extends the P1 send results with local logs, summary, and manual-reprocessing output.

### Parallel Opportunities

- Setup: T001 and T002 operate on separate files.
- Foundation: T003, T004, and T006 operate on separate files; T005 follows T004.
- User Story 1: T007-T011 are separate test files and can be authored in parallel. Afterward T012 and T013 can proceed in parallel; T014-T016 can also be implemented concurrently once their configuration/contracts prerequisites are ready.
- User Story 2: T018 and T019 are separate test files; T020 and T021 are separate implementation files and can proceed in parallel after the tests.
- User stories themselves are not parallelizable because User Story 2 consumes the result types and batch flow delivered by User Story 1.

## Parallel Example: User Story 1

```text
After Phase 2, author these independent tests together:
T007 EvolutionOptionsTests and SendModeOptionsTests
T008 MessageFileReaderTests
T009 EvolutionSenderTests with FakeHttpMessageHandler
T010 BatchSenderTests with injected delay/random providers
T011 DryRunSenderTests

After the tests are in place, split implementation by file:
T012 EvolutionOptions, SendModeOptions, and EvolutionConfigurationLoader
T013 MessageFileReader
T014 EvolutionSender
T015 DryRunSender
T016 BatchSender

Run T017 only after all implementation pieces are ready.
```

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Setup and Foundational phases.
2. Write and fail the User Story 1 tests before implementing behavior.
3. Implement mode/config validation, message parsing, both senders, preflight, and sequential rate-limited sending.
4. Validate User Story 1 independently; confirm no-flag behavior remains v1 and dry-run makes no API request.
5. **STOP and VALIDATE** the MVP before enabling any live send.

### Incremental Delivery

1. Complete Setup and Foundational phases.
2. Deliver User Story 1 as the MVP with explicit send mode, preflight, dry-run, order, and rate limit.
3. Add User Story 2 outcome logs, summary, and failed-message reprocessing file.
4. Run automated tests/build, then perform the documented smoke test only on a non-production group.

## Notes

- Every task uses the required checkbox, sequential ID, optional `[P]`, story label where applicable, and concrete repository path.
- `[P]` marks work in different files with no dependency on unfinished work.
- Test tasks are included because xUnit with fake HTTP and injected timing was explicitly requested.
- No task introduces a new application project, automatic scheduling, database history, image sending, or Mercado Livre integration.
- Live-send smoke testing is an operator action and must never target a production group during validation.
