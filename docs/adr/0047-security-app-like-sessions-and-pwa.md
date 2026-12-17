# ADR-0047: App-like sessions (server-side session store, silent re-login, revocation) and the PWA app shell

Accepted · security · 2026-12-17

Owner decision 2026-12-17 (#50, factory phase); covers #35 and the logout part of #37. Amends ADR-0026 (session lifetimes, tokens, server-side store) and ADR-0036 (claim roles refresh).

## Context
- Users expect an installed web app to behave like a native one: no sign-in every morning, yet a stolen laptop or a fired employee must lose access.
- ADR-0026 keeps the session in the cookie (30 min idle, 8 h absolute, browser-session cookie) with no refresh token; the shell also signs out after 30 min idle. Nothing can end a session early, and IdP roles refresh only at the next sign-in (ADR-0036).
- An expired session mid-edit sends the tab to the login page and loses the form (#35).
- The template ships no manifest and no service worker (ADR-0046 left a `refreshApp` hook for one).
- Guiding rule: less code for client apps, room to customise, no over-engineering.

## Decision
- **Server-side session store** (native `CookieAuthenticationOptions.SessionStore`): `AddModeratoBff()` always sets `BffTicketStore : ITicketStore` over `IDistributedCache`; the cookie carries only the session key. The app picks the cache: `Moderato.AspNetCore.Bff.SqlServer` (`AddModeratoBffSqlServerSessionStore("<connection>")` = `AddDistributedSqlServerCache`, table `bff.Sessions`, migration `BffSessionStoreMigrations.MigrateUp` for the Migrator); Redis or own = any other `IDistributedCache`. The in-memory cache is refused outside Development/Testing (sessions lost on restart, broken scale-out).
- **Cookie**: `__Host-` name, HttpOnly, Secure, SameSite=Strict, path `/`, now **persistent**. The OIDC handler's correlation and nonce cookies keep the handler's defaults (the only cookies the cross-site callback needs).
- **Lifetimes** (`Moderato:Bff`): `IdleTimeout` 30 days (sliding, `SlidingExpiration`), `AbsoluteLifetime` 90 days (ticket property, checked in `OnValidatePrincipal`, as today). The store entry expires with the ticket.
- **Tokens server side**: `SaveTokens` into the stored ticket; `offline_access` is requested. In `OnValidatePrincipal` an expired access token is refreshed at the token endpoint and the rotated refresh token stored (one refresh per session at a time; on `invalid_grant` the ticket is re-read first, another request may have rotated it). `invalid_grant` = revoked at the IdP (password change, disabled user) → session ends. A new ID token in the response refreshes the IdP roles/permissions. Downstream calls read the token natively: `HttpContext.GetTokenAsync("access_token")`. No refresh token from the IdP → no refresh; the lifetimes still apply.
- **Silent re-login**: `/bff/login` for the OIDC scheme first sends `prompt=none`; `login_required`/`interaction_required`/`consent_required` on the callback retries once interactively. Live IdP session → back in the app without a login page. Windows sign-in is silent already; local accounts show their form.
- **Revocation** (`IBffSessionRevoker`, checked in `OnValidatePrincipal`, lookups cached in memory ≤ 1 min, so effect within a minute):
  - Logout removes the store entry.
  - **Sign out everywhere**: `/bff/logout?…&everywhere=true` (same session-id check) → `RevokeAllAsync(sub)` writes a per-user marker; sessions issued before it are rejected.
  - **IdP logout**: `POST /bff/backchannel-logout` (validated logout token: issuer, audience, signature, `events`, no `nonce`) and `GET /bff/frontchannel-logout?iss=&sid=` (Entra ID only sends front-channel) mark the IdP session (`sid`, kept in the session) or, without `sid`, the user.
  - Password or role change: OIDC through the refresh above; app code calls `RevokeAllAsync`. Local-account password change and security stamp: #167; database roles: role refresh of #123.
- **Step-up**: endpoint option `.RequireRecentSignIn(TimeSpan maxAge, string? acr = null)` = an authorization requirement on the session's `auth_time` (and `acr`); failing it answers 401 `bff.recent-sign-in-required` with `maxAge`/`acr`. The shell re-signs in (`/bff/login?maxAge=&acr=` → OIDC `max_age`, `acr_values`; local: the form). No `auth_time` = not recent.
- **Shell** (`@moderato-dev/shell`): session check = `GET /bff/user` when the tab becomes visible or comes online, plus every API 401 (no extra endpoint, no timer: API calls slide the session). Session gone → **session-expired dialog** over the page (form stays); "Sign in" opens `/bff/login?returnUrl=/bff/signed-in` in a new tab, which posts `signed-in` on `BroadcastChannel('moderato-session')` and closes; every tab reloads the user and closes the dialog; the user saves again. Logout in one tab shows the dialog in the others. A network error is offline, not signed out. The shell's idle sign-out (`idleTimeoutMinutes`) defaults to off (0); an app for shared devices sets it.
- **PWA in the template**: `public/manifest.webmanifest` (name, icons incl. maskable, `display: standalone`, theme colour), `<link rel="manifest">`, apple-touch-icon; offline app shell through `vite-plugin-pwa` (Workbox precache of the build, navigation fallback to `index.html`, never `/bff/*` or the API, `registerType: 'prompt'`); `main.tsx` passes its update function as `refreshApp` (ADR-0046). CSP needs no change (`worker-src` falls back to `script-src 'self'`).
- **iOS**: an installed PWA has its own cookie jar: the user signs in once inside the PWA, separately from Safari. In standalone mode a new tab opens outside that jar, so the shell re-signs in the same window there (the unsaved-changes prompt still guards).

## Rejected
|Alternative|Why|
|-|-|
|Session in the cookie (ADR-0026)|Cannot be revoked; tokens would make it large|
|Per-user list of session keys for "sign out everywhere"|`IDistributedCache` cannot enumerate, and a read-modify-write list races; a marker is one write. A "your devices" page needs a real table: follow-up|
|Separate keep-alive/status endpoint or timer|`/bff/user` and normal API calls already slide and report the session|
|Refresh tokens in the browser, silent renew in an iframe|Tokens in JavaScript (ADR-0026); third-party cookie blocking breaks iframes|
|Re-login by redirecting the current tab|Loses form state (#35)|
|Hand-written service worker|Must reimplement precache revisioning; Workbox via `vite-plugin-pwa` is the Vite standard|
|Duende BFF server-side sessions|Paid (ADR-0006)|

## Consequences
- Breaking defaults (30 days/90 days, persistent cookie, store required, shell idle sign-out off): upgrade guide; `BffOptions` gains no lifetime options, only defaults change.
- Each request reads the session entry (SQL Server cache: one row by key); revocation markers add a cached read.
- `Moderato.AspNetCore.Bff.SqlServer` is a new package; the template's Host and Migrator call it.
- ADR-0026's "no access or refresh token" and ADR-0036's "claim roles refresh at the next sign-in only" no longer hold for OIDC sessions.

## Follow-ups
- `feat(bff): list and end own sessions per device` (needs a session table).
- `feat(bff): Entra ID authentication context (claims challenge) for step-up` (Entra uses `claims`, not `acr_values`).
- `feat(shell): keep unsaved form input across a same-window re-login` (iOS standalone PWA).
- `feat(templates): push notifications and background sync for the PWA` (not decided; only when an app needs it).
