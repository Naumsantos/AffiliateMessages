# Evolution API Contract

Target Evolution API version `2.3.7` using raw `HttpClient`; no SDK is used.

## Session preflight

- **Method and path**: `GET {ApiBaseUrl}/instance/connectionState/{InstanceName}`
- **Headers**:
  - `apikey: <secret from an approved local secret provider>`
- **Response**:

```json
{
  "instance": {
    "instanceName": "<instance>",
    "state": "open"
  }
}
```

Only `instance.state == "open"` allows the batch to proceed. `close`, `connecting`,
unknown or missing state, unsuccessful HTTP status, invalid JSON, or transport failure
blocks the batch before the first message attempt. No message is sent when preflight
fails.

## Send text

- **Method and path**: `POST {ApiBaseUrl}/message/sendText/{InstanceName}`
- **Headers**:
  - `Content-Type: application/json`
  - `apikey: <secret from an approved local secret provider>`
- **Request body**:

```json
{
  "number": "<configured group identifier>",
  "textMessage": {
    "text": "<original generated message>"
  },
  "linkPreview": true
}
```

- **Success**: The 2.3.7 OpenAPI documents HTTP `200` and a JSON response with `key`,
  `message`, and `status`. Record the message as `AcceptedByApi`; do not claim delivery
  or read confirmation.
- **Failure**: Any non-success response or transport/timeout failure is recorded for
  that message; the batch continues. Do not retry automatically.
- **Sensitive data**: Never log the `apikey` header or include it in exception output.
  Sanitize and bound any remote error text before logging.

## Link preview

Set `linkPreview` to `true` for the text message. The documented synchronous contract
does not expose a preview-ready signal. The batch delay allows the WhatsApp session time
to prepare it, but a preview is not guaranteed on every recipient client.

## Group recipient compatibility

The official OpenAPI schema types `number` as a string and describes a phone number;
it does not explicitly define group-JID behavior. Supply the configured group identifier
as an opaque value and confirm acceptance with a non-production test group running
version 2.3.7 before live sending.

## References

- [Official Evolution API Message OpenAPI](https://docs.evolutionfoundation.com.br/api-reference/openapi/Evolution-API/message.yaml)
- [Official Evolution API Instance OpenAPI](https://docs.evolutionfoundation.com.br/api-reference/openapi/Evolution-API/instance.yaml)
- [Evolution API overview](https://docs.evolutionfoundation.com.br/evolution-api/index.md)
