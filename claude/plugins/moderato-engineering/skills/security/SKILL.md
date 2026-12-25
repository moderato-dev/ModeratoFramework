---
name: security
description: Applies the Moderato security baseline - object-level authorization, 403 vs 404, error leakage, log injection, headers, CORS, secrets, token handling, supply chain. Use when touching auth, input, errors, headers, secrets, personal data or external tokens, or when reviewing for security.
---

# Security baseline

Security by design, not by obscurity.

## Access
- ASP.NET Core policies; permissions on roles (the app maps roles; modules ship only permissions, framework modules one per use case: ADR-0039); resource-based in the handler (ADR-0049: `IAuthorizationService.CanAsync`, a resource `AuthorizationHandler`), never decided in the endpoint. Permissions do not travel (ADR-0068): a use case that sends a message or plans a job checks the user's permission first; the work behind it runs as a system actor with full rights within the tenant.
- Authorize **every object**, not only the endpoint (IDs are guessable).
- May not know it exists (other tenant) → 404; else missing rights → 403. The tenant in a URL or header grants nothing: the user needs that tenant in the token or a session in it ([tenant resolvers](../../../moderato-dotnet/skills/packages/references/Moderato.AspNetCore.MultiTenancy.md#choose-the-resolvers)).
- Frontend sign-in: cookie BFF in the API host (`Moderato.AspNetCore.Bff`; no tokens in JS): `__Host-bff` session cookie; with it every request (any method) needs `X-CSRF: 1` (`RequireBffCsrfHeader()` on the module group, 400 otherwise; a file link or image: `OpenedByBrowserMetadata`); the API answers 401/403 Problem Details, never a redirect; the identity provider's roles become permissions only through `Moderato:Bff:RolePermissions`, or with `Moderato.AspNetCore.Identity` (ADR-0036) through app users: every sign-in scheme (OIDC, persona) is a login of an app user, `sub` = app user id = `ICurrentUser.UserId` = shell `user.id`, roles from the one role source, permissions from the role providers, refreshed by cookie re-validation; blocking a user, another password or other roles ends every session at once; shared devices: `Moderato:Bff:Session:LockAfter` locks the screen; app users are stored by the identity module (`AddIdentityModule`, ADR-0062; an app with tenants chooses `UseUsersPerTenant()`, else it does not start), an equal e-mail never links a login; users and roles in Entra: `UseProviderManagedUsers(roleMap)` (claims → static roles in code; restrict who gets a token at the provider), one role source per app; roles managed in the app: `ManageRoles` (levels per role in code, own roles only with `AllowOwnRoles`, nobody gives a permission they do not have, a role on a unit: `IAccessResolver` in the handler); other modules follow the app user events, never the tables; resolvers match only verified claims (`email_verified`); persona sign-in never in Production; Windows sign-in: `AddModeratoBffWindowsSignIn()` (Negotiate challenged once at `/bff/login?scheme=windows`, then the same cookie; `sub` = SID, no SID no session), not with Identity yet (#123); local sign-in (in-app accounts): `AddModeratoBffLocalSignIn<TUser>()` on ASP.NET Core Identity (`/bff/login?scheme=local` → the sign-in pages at `/account`, `CheckPasswordSignInAsync` with lockout, then the same cookie; `sub` = Identity user id; one failure message, logs without user name or password; the post limits attempts itself, per IP + user name and per IP: `Moderato:Bff:LocalSignInRateLimit`), not with Identity app users yet (#123); "my" items filter on `ICurrentUser.UserId` in the handler. Bearer-only hosts: `builder.AddModeratoBearer()` instead of `AddModeratoBff()` (`--api-auth bearer`).
- Sign-in pages ([sign-in-pages.md](../../../moderato-react/skills/react-frontend/references/sign-in-pages.md), ADR-0069): own bundle at `/account`, no code of the app or from elsewhere, the server decides the step. An account whose password someone else chose: `HasOneTimePassword`. First admin with local accounts: the Migrator, from secret settings; remove the password after the first sign-in.
- Access for other programs (API, MCP clients): the app is its own OAuth 2.1 server ([Moderato.Modules.AuthorizationServer](../../../moderato-dotnet/skills/packages/references/Moderato.Modules.AuthorizationServer.md), ADR-0066). An endpoint takes an access token only with `AcceptAccessToken()` (next to the session) or `RequireAccessToken()`. The app declares permission groups (`AddPermissionGroup`); a call never gets more than its user may do now. Register applications through `IApplications`; which AI products may register themselves is a choice of the host (`UseMcpClients`), and so is whether the user's consent is remembered (`UseConsentMemory`); `IsTrusted` (no question to the user) only for your own. Blocking a user → also `IUserConnections.EndAllAsync`; a user who takes an application's access away → `EndAsync`. A program of one user (the factory) uses a personal key: `server.AllowPersonalKeys("read", "propose")`, `IPersonalKeys` (expiry required, hashed, shown once; revoke = 401). Tools for AI clients: [Moderato.AspNetCore.Mcp](../../../moderato-dotnet/skills/packages/references/Moderato.AspNetCore.Mcp.md), a permission per tool. A critical action (refund, delete, rights) is `[OnlyInApp]`: no tool, a link instead ([critical-actions.md](references/critical-actions.md)).
- No sign-in (`--auth none`, ADR-0036; API/worker only or a public site): no scheme; app module endpoints `AllowAnonymous()` (`moderato-feature --allow-anonymous`; convention test `ServingWithoutSignIn`), framework module endpoints keep their permission (unusable); the web app `startApp({ signIn: false })`. Anything that needs a user (personal data, admin) needs sign-in.

## Features that open a door (ADR-0063)
A feature opens a door when it adds a way in, gives extra rights or shows data to someone new: passkeys, two-factor, self-registration, forgot password, support access, personal keys, API or MCP access, file share links.
- Framework: its own package plus one `Add…()` line in code. Leaving it out = no line, no package; settings only tune what the line added. Package without its line: the feature is off and the host logs a warning at start → add the line or remove the package.
- Client app: no own package needed, but one visible line in the module or `Program.cs`. Never only a configuration switch.

## Errors and logs
- 500 = generic + `traceId`; developer page only locally; never echo raw input.
- Message templates only (no interpolation); no personal data or secrets in logs or audit values.

## Transport
- HTTPS + HSTS; strict CSP with `frame-ancestors`, chosen by response content type: API responses `SecurityHeaders:ContentSecurityPolicy` (nothing loads), HTML (the SPA the host serves) `SecurityHeaders:HtmlContentSecurityPolicy` (same-origin scripts and styles; no override needed for a standard Vite build); `Permissions-Policy`; `nosniff`; `Referrer-Policy`.
- CORS: explicit origins per env. Rate limits per user and per application (`AddModeratoRateLimits`), stricter on sign-up and uniqueness checks.

## Secrets and tokens
- Key Vault, managed identities, user secrets locally. No secret in git, also no development one: first a public client or a managed identity; unavoidable (two processes share it): `AddModeratoSharedSecret` generates it in Development, the start fails without it elsewhere.
- A password or key an admin sets at runtime: a secret setting (`SecretReference`, value in the secret store), write-only in API and UI.
- Never forward our token; never tokens in messages or the outbox. External trace headers not trusted; no baggage to third parties.

## Supply chain
- Template `security.yml` (gitleaks, Trivy, PSRule) fails on high/critical; triage only in its suppression files, each entry with reason and expiry. Paid opt-ins (Aikido, GitHub Code Security) replace it: `${CLAUDE_PLUGIN_ROOT}/skills/security/references/scanning.md`.
- New package or major upgrade → human.

Review checklist: `${CLAUDE_PLUGIN_ROOT}/skills/review/checklists/security.md`.
