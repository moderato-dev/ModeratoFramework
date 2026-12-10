---
name: security
description: Applies the Moderato security baseline - object-level authorization, 403 vs 404, error leakage, log injection, headers, CORS, secrets, token handling, supply chain. Use when touching auth, input, errors, headers, secrets, personal data or external tokens, or when reviewing for security.
---

# Security baseline

Security by design, not by obscurity.

## Access
- ASP.NET Core policies; permissions on roles; resource-based via `IAuthorizationService`.
- Authorize **every object**, not only the endpoint (IDs are guessable).
- May not know it exists (other tenant) → 404; else missing rights → 403.
- Frontend sign-in: usually BFF (no tokens in JS).

## Errors and logs
- 500 = generic + `traceId`; developer page only locally; never echo raw input.
- Message templates only (no interpolation); no personal data or secrets in logs or audit values.

## Transport
- HTTPS + HSTS; strict CSP with `frame-ancestors`; `Permissions-Policy`; `nosniff`; `Referrer-Policy`.
- CORS: explicit origins per env. Rate limiter, stricter on login and uniqueness checks.

## Secrets and tokens
- Key Vault, managed identities, user secrets locally.
- Never forward our token; never tokens in messages or the outbox. External trace headers not trusted; no baggage to third parties.

## Supply chain
- Aikido in every PR; new package or major upgrade → human.

Review checklist: `${CLAUDE_PLUGIN_ROOT}/skills/review/checklists/security.md`.
