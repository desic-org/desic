---
paths:
  - "src/Bff/**/*"
  - "test/Bff.Tests.Functional/**/*"
---

# Bff

The backend-for-frontend is the only address that the browser uses. What it does and its settings are in `src/Bff/README.md`.

- It has no business logic and no references to the other layers.
- The tokens stay in the encrypted `SameSite=Strict` cookie (`AccessTokenRenewal` renews them). **Never let a token reach the browser in another way.**
- Requests that can change something need `Sec-Fetch-Site: same-origin`.
- `SecurityHeaders` adds a Content-Security-Policy that blocks inline scripts (except with the Vite dev server) and everything from other addresses, and `Cache-Control: no-store` to answers of `/api` without a `Cache-Control` of their own.
- **Never compress an answer of `/api`**, because its size can then reveal secrets in it. Only `/assets` of the built frontend is compressed (`Frontend.cs`). So keep `UseResponseCompression` inside its `UseWhen`, leave `EnableForHttps` off, and don't forward `Accept-Encoding` to the Api.
- Without `Frontend:Address` (when deployed) it serves the built frontend from `wwwroot`. The workflow (the artifact `bff`) and `src/Bff/Dockerfile` put it there.
- Its functional tests use no database. They replace the identity provider, the api and the frontend.
