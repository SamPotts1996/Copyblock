# Local adapter interface

Each adapter owns route selection. Only the adapter may call `POST http://127.0.0.1:7319/v1/check`. Use `Content-Type: application/json` and `Authorization: Bearer <COPYBLOCK_KEY>`. Never forward the caller's authorisation header. The secret is only for the local service. Disable outbound proxying and redirects and bound the request time.

## Request

Send these fields as strings. Missing optional values use an empty string. Keep the JSON body below 32 KiB.

```json
{
  "method": "GET",
  "kind": "page",
  "target": "/portfolio?view=grid",
  "userAgent": "ExampleReader/1.0",
  "brands": "",
  "site": "",
  "cookie": "",
  "nonce": "",
  "mark": ""
}
```

| Field | Source |
| --- | --- |
| `method` and `kind` | GET or HEAD for `page` or `asset`. POST only for `check`. |
| `target` | Raw local path and query, up to 2,048 visible ASCII characters. No absolute URLs, fragments, backslashes, leading double slashes or encoded path separators. The form target is exactly `/_copyblock/check`. |
| `userAgent` and `brands` | Original User-Agent and optional Sec-CH-UA, up to 1,024 characters each. The example declaration is deliberately unsupported. |
| `site` | Optional Sec-Fetch-Site. For a form it must be same-origin when present. Validate the public origin at the web boundary. |
| `cookie` | Only the 32-character hexadecimal value of `__Host-cb-reading`. Exclude all other cookies. |
| `nonce` and `mark` | Only for a form. Parse a small URL-encoded body containing exactly one 32-character hexadecimal nonce and one mark of 0, 1 or 2. The mark is the button index for every puzzle. Reject duplicate fields. |

The Host owns [puzzle and response settings](collective.md). Never accept a puzzle type, template or branding file from the request. Send the selected branding landing and each protected content page as `page`. Use `asset` for protected files or data. The Host compares the landing path without the query or trailing slash and makes its decision independently on each request.

## Response contract

Continue to the protected handler only on **204** for a read. Use private, no-store and CDN no-store response headers for every selected request, including successful passes. Never interpret a 200 from the service as approval. Its body is the visitor form, approved branding page or selected static decoy.

Relay 200, 303, 400, 403, 409, 429 and 503 using the status and body as received. Return no body for HEAD. Only forward the reading cookie, a validated local Location on 303, Retry-After, Content-Type, Content-Security-Policy and X-Robots-Tag. Preserve the CSS bytes and policy together. Respond with a generic 503 on timeouts, authentication errors, malformed replies or unexpected statuses. Keep the secret and upstream errors out of the response.

Use one trusted host and one application per network namespace. Never publish this endpoint to a browser. The service does not authorise individual users and has no remote access to application code.
