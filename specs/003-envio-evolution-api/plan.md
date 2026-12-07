# Implementation Plan: Envio de mensagens via Evolution API

**Branch**: `003-envio-evolution-api` | **Date**: 2026-11-30 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/003-envio-evolution-api/spec.md`

## Summary

Preserve the existing .NET 8 executable and its default CSV-to-`messages.txt` workflow.
When explicitly requested, the CLI either previews the generated messages with
`--dry-run` or sends them to the configured WhatsApp group with `--send`. A single
`BatchSender` uses `IMessageSender`, applies configurable randomized delays, records
each result, and continues after message-level failures. The Evolution integration uses
the documented text-message endpoint through `HttpClient`; no SDK or additional
application project is introduced.

## Technical Context

**Language/Version**: C# / .NET 8, matching the existing executable and constitution.

**Primary Dependencies**: Existing Microsoft.Extensions.Configuration and logging
packages plus the user-secrets configuration provider; `HttpClient` and
`System.Text.Json` for the Evolution API; existing xUnit test project. No Evolution SDK.

**Storage**: Existing `messages.txt` and `logs.txt`; add configurable local send-result
and failed-message files. No database or remote history store.

**Testing**: Existing xUnit project, using a fake `HttpMessageHandler` and injected
delay/random sources so tests do not wait in real time.

**Target Platform**: Windows local console execution. The existing `--ui` local web
host remains unchanged and does not send messages.

**Project Type**: Existing single .NET executable with a local UI mode; no new
application project. Reuse the existing test project.

**Performance Goals**: Send attempts remain strictly sequential. Every gap between
attempt starts is at least the configured minimum; no throughput target overrides the
rate limit.

**Constraints**: `--send` is the only mode that can contact Evolution API.
`--dry-run` performs no network request. With neither flag, behavior remains v1.
`--send` and `--dry-run` together are rejected before sending. Jitter minimum is at
least 10 seconds, with a default range of 10-15 seconds. The target Evolution API
contract is fixed at version 2.3.7. Before a live batch, the connection-state endpoint
must report `open`; otherwise the batch is blocked before the first send. The API key is
loaded only from user-secrets or an environment variable, never from committed
`appsettings.json` or CLI arguments; the generic command-line configuration provider
must not be allowed to supply or override the key.
Timeouts, 5xx, and other unsuccessful message outcomes are not retried automatically.
Successful HTTP responses mean accepted by the API, not confirmed delivered to the group.

**Scale/Scope**: One generated batch, one configured group, sequential message attempts,
per-run results and a file of failed message bodies. Scheduling, database history,
image sending, and Mercado Livre integration are excluded.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle or restriction | Design evidence | Gate |
|---|---|---|
| I. Local processing and bounded AI | CSV parsing, Ollama, and message generation remain local. Only the final generated text is sent to the configured Evolution API; no product data is sent to cloud AI. | PASS |
| II. Resilience | A disconnected session blocks the batch before any message attempt. Once sending starts, BatchSender records each outcome and continues after individual failures; cancellation marks remaining messages not processed. | PASS |
| III. Test-First | xUnit tests cover ordering, jitter boundaries, isolated failures, session preflight outcomes, HTTP payload/authentication, and dry-run non-delivery using fakes. | PASS |
| IV. Simplicity | Keep one executable and the existing test project; use raw HttpClient and a small sender interface instead of an SDK or new project. | PASS |
| V. Language and identifiers | User-facing messages and logs remain Brazilian Portuguese; technical identifiers follow existing English naming conventions. | PASS |
| VI. Safe sending | DryRunSender is available through `--dry-run`; actual sends require explicit `--send`. Jitter is uniformly selected from configured whole seconds, defaults to 10-15, and cannot be configured below 10 seconds. | PASS |
| VII. Monetary validation | Sending transports already-generated text and never calculates or changes monetary values. Existing code remains responsible for monetary parsing and validation. | PASS |
| .NET 8, Ollama, local output, no Mercado Livre | Existing platform, AI behavior, and `messages.txt` output remain in place; no Mercado Livre integration is added. | PASS |

No constitution violations are identified. Evolution API transmission is the explicitly
requested delivery operation; it does not move AI processing or product calculations to
a cloud AI service.

**Post-Design Gate**: PASS. The updated research, data model, and contracts target
Evolution API 2.3.7, verify connection state before sending, preserve the explicit
dry-run path, enforce the 10-second minimum rate limit, keep the API key out of tracked
configuration, and distinguish API acceptance from delivery confirmation.

## Project Structure

### Documentation (this feature)

```text
specs/003-envio-evolution-api/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
└── contracts/
    ├── command-line-and-configuration.md
    ├── evolution-api.md
    └── local-files.md
```

### Source Code (repository root)

```text
src/AffiliateMessages/
├── Program.cs
├── Configuration/
│   └── AppOptions.cs
├── Models/
│   └── existing product and generated-message models
└── Services/
    ├── existing CSV, phrase, formatting, and message-writing services
    ├── IMessageSender / EvolutionSender / DryRunSender
    ├── BatchSender and delay/random abstractions
    └── message-file reader and send-result writers

tests/AffiliateMessages.Tests/
├── Configuration/
└── Services/
    ├── fake-HttpMessageHandler EvolutionSender tests
    ├── deterministic BatchSender timing and failure-isolation tests
    └── CLI/configuration behavior tests
```

**Structure Decision**: Extend the existing executable under
`src/AffiliateMessages` and add tests under the already-referenced
`tests/AffiliateMessages.Tests`. The existing local UI remains out of the send flow;
the new flags apply to console mode only.

## Complexity Tracking

No constitution violations or additional projects require justification.
