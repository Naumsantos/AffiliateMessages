# Research: Evolution API text payload and link preview

## Decision: use the text-send operation with link preview enabled

**Decision**: For each message, send the original text to
`POST /message/sendText/{instanceName}`. The documented request has a recipient
`number`, a nested `textMessage.text`, and an optional boolean `linkPreview`. Use the
configured group identifier as the recipient value and set `linkPreview` to `true`.

**Rationale**: The user selected text mode and wants to preserve the generated URL. The
current official OpenAPI definition for Evolution API 2.3.7 defines the text operation
and exposes `linkPreview`; image sending is unnecessary and depends on a product image
that is not part of this feature.

**Alternatives considered**:

- Send a media message with an image and caption: excluded by the user; no product image
  contract is available in this feature.
- Omit the preview option: rejected because it does not match the requested link preview
  behavior.

## Decision: treat preview rendering as client-side and not as delivery confirmation

**Decision**: Enable `linkPreview` and let the existing randomized inter-message delay
elapse before the next attempt. Do not wait for a separate preview-ready signal and do
not mark delivery successful based on preview appearance.

**Rationale**: The documented synchronous response contains message metadata and a
status, but does not define a preview-rendered event or readiness field. The preview
cannot be reliably confirmed through this send response. The delay gives the WhatsApp
session time to prepare the preview, but the client may still choose not to display it.

**Alternatives considered**:

- Poll for preview readiness: no such endpoint or response contract was found in the
  official send-text schema.
- Send a separate image and caption: not in scope and requires an image source.

## Decision: no automatic retry after uncertain or unsuccessful outcomes

**Decision**: Treat non-success HTTP responses and transport failures as per-message
failures, record them, and proceed to the next message without retrying.

**Rationale**: A timeout can occur after the remote session accepted a message. The
published text-send schema does not define an idempotency key. Retrying could therefore
send a duplicate. This follows the user's explicit no-retry decision for timeouts and
5xx responses.

**Alternatives considered**:

- Retry timeouts or 5xx responses: rejected because delivery may already have occurred.
- Stop the entire batch on a failed message: rejected by the acceptance criteria and
  resilience principle.

## Decision: require an open Evolution session before the batch

**Decision**: Before the first message in `--send` mode, call
`GET /instance/connectionState/{instanceName}`. Proceed only when the response reports
`instance.state` as `open`. For `close`, `connecting`, an unrecognized state, or an
unsuccessful/invalid response, block the batch before sending any message.

**Rationale**: The user clarified that a disconnected session must block the batch before
the first message. The official Evolution API 2.3.7 instance contract provides a
connection-state endpoint with `open`, `close`, and `connecting` states. Failing closed
avoids recording every message as a predictable per-message failure.

**Alternatives considered**:

- Let the first send discover a disconnected session: rejected because the user requires
  preflight and it would begin a batch that cannot succeed.
- Treat `connecting` as ready: rejected because it does not confirm an active session.

## Decision: reuse the process-scoped HttpClient and keep the API key in local secret providers

**Decision**: Reuse the existing process-scoped `HttpClient` for all Evolution requests.
Load the API key from .NET user-secrets or the `Evolution__ApiKey` environment variable;
do not store it in committed `appsettings.json`, a command-line argument, or output logs.
Add a `UserSecretsId` to the existing executable project for local user-secrets support.
Ensure the generic command-line configuration provider cannot supply or override this
key; environment variables may override user-secrets when both approved sources exist.

**Rationale**: Microsoft recommends reusing `HttpClient` instances rather than creating
one per request. The existing CLI already creates one client per process, so the sender
can share that lifetime without introducing an SDK or a new project. Environment
User-secrets support local development and environment variables support deployment;
both keep credentials out of tracked settings.

**Alternatives considered**:

- Construct a new `HttpClient` for each message: rejected because it needlessly creates
  separate connection pools.
- Add an Evolution SDK or extra application project: rejected by the user's architecture
  constraints.
- Put the key in committed `appsettings.json` or CLI arguments: rejected by the
  security requirement.

## Evidence and compatibility notes

- The [official Evolution API documentation](https://docs.evolutionfoundation.com.br/evolution-api/index.md)
  identifies Evolution API as a REST API supporting Baileys (WhatsApp Web) and Meta
  Cloud API. This feature targets the Baileys/WhatsApp Web session.
- The [official Message OpenAPI definition](https://docs.evolutionfoundation.com.br/api-reference/openapi/Evolution-API/message.yaml)
  declares `POST /message/sendText/{instanceName}`, a required `number` and
  `textMessage.text`, optional `linkPreview`, an expected HTTP 200 response, and a
  `MessageResponse` with `key`, `message`, and `status`.
- The [official instance OpenAPI definition](https://docs.evolutionfoundation.com.br/api-reference/openapi/Evolution-API/instance.yaml)
  documents API-key authentication in the `apikey` header and
  `GET /instance/connectionState/{instanceName}`. Its response has
  `instance.state` with values `open`, `close`, and `connecting`.
- The official Message and Instance OpenAPI documents both identify version 2.3.7.
  This is the supported contract version; other server versions require separate
  compatibility validation.
- The `number` field description says phone number with country code and does not
  explicitly document group identifiers. The implementation must treat the configured
  group ID as opaque and verify it against the deployed instance and a test group in the
  quickstart smoke test. Do not infer group-send support solely from the schema.
- The official schema does not define whether a preview has finished rendering or
  guarantee that recipients will see one. HTTP success confirms the API operation
  response, not preview visibility or recipient read status.
- Microsoft's [HttpClient guidelines](https://learn.microsoft.com/en-us/dotnet/fundamentals/networking/http/httpclient-guidelines)
  recommend long-lived client instances or clients created through `IHttpClientFactory`,
  rather than constructing one for each request. Reusing the existing process-scoped
  client satisfies this constraint.
- Microsoft's [application secrets guidance](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets?view=aspnetcore-8.0)
  says not to store secrets in source code or configuration files and describes
  environment variables as a way to override configuration values.
