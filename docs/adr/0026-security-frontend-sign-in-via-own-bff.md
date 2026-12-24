# ADR-0026: Frontend sign-in through the host's own BFF

Accepted · security · 2026-12-11

Amendment decided 2026-12-16: several schemes, see ADR-0036 (#96)

Amendment decided 2026-12-17: server-side session store, 30-day/90-day lifetimes, refresh tokens server side, revocation, see ADR-0047 (#50)

Amended by ADR-0069 (#222): the sign-in pages are their own bundle at `/account`

## Context
- Tokens in JavaScript are stealable (XSS). The default app is one host: API and static frontend on the same origin.
- Duende BFF is paid (ADR-0006); the ASP.NET Core cookie and OpenID Connect handlers are enough.

## Decision
- `Moderato.AspNetCore.Bff`, opt-in in the host (`builder.AddModeratoBff()` in the app template; `builder.AddModeratoBearer()` for a frontend hosted elsewhere, ADR-0051): OIDC code flow with PKCE against any standards-compliant provider (Keycloak locally, Entra ID in Azure), `/bff/login`, `/bff/logout`, `/bff/user`.
- Session: a `__Host-bff` cookie (`HttpOnly`, `Secure`, `SameSite=Strict`, no domain), claims in the cookie, sliding idle timeout (30 min) plus an absolute lifetime (8 h). Only the ID token is kept (for `id_token_hint`); no access or refresh token: same-host API calls need none.
- CSRF: a request that carries the session cookie must send `X-CSRF: 1` on every method (`RequireBffCsrfHeader()` on the module group, 400 `bff.csrf-header-required`). Requests without the cookie (bearer clients, test sign-in, webhooks) pass. Exception (#330): a `GET` marked `OpenedByBrowserMetadata` (a file link or image, where a page cannot add headers) passes on `Sec-Fetch-Site: same-origin` or `none`, which only the browser sets.
- The API answers 401/403 as Problem Details, never a redirect.
- Roles from the identity provider (`Moderato:Bff:RoleClaimType`) become permissions only through `Moderato:Bff:RolePermissions`; an unmapped role grants nothing. Tenant from the ID token claim (`tenant_id`).
- The contract is shared with `@moderato-dev/shell` (`auth.ts`).
- YARP proxy mode (separately hosted API, token forwarding) is not built; it would be added only for that case.

## Rejected
|Alternative|Why|
|-|-|
|SPA with tokens in browser storage|XSS can read them|
|Duende BFF|Paid (ADR-0006)|
|Server-side session store by default|More infrastructure; the cookie holds a small session; `SessionStore` can be set later|

## Consequences
- Front-channel/back-channel logout from the identity provider and translations of the two BFF problem codes are not built.
- Roles, tenant and email must be in the ID token (userinfo is not read).
