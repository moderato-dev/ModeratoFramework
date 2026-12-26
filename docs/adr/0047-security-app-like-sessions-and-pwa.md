# ADR-0047: App-like sessions (server-side session store, silent re-login, revocation) and the PWA app shell

Accepted · security · 2026-12-17

Owner decision 2026-12-17 (#50, factory phase); covers #35 and the logout part of #37. Amends ADR-0026 (session lifetimes, tokens, server-side store) and ADR-0036 (claim roles refresh).

Amendment (#235, owner decision 2026-12-24), replaces the shell's idle sign-out and, for app users, the revocation markers:
- The identity module keeps a row per session (`identity.UserSessions`), asked at every request. It holds the stamp the user had at the sign-in; a block, another password or other roles give the user a new stamp in the same transaction, so every session has ended when the change is saved. No list to update, no marker that can be lost.
- A change of a role itself ends no session: one edit would sign a whole organisation out. The role refresh applies it.
- Session times and lock time are layered settings (`Moderato:Bff:Session`); a tenant can only shorten the session times.
- **Screen lock** instead of idle sign-out: background sync goes on, unsaved work stays. Only a sign-in later than the lock opens it, with every way the app has; a separate PIN would be a second password to manage. The lock is the browser's: it hides an unattended screen, it is no protection against someone with developer tools.
- History: IP address and device 90 days, the app's choice; the audit log keeps the sign-in without them.

Amendment (#192, #37, owner decisions 2026-12-24), replaces the token, revocation-marker and claim-role parts below:
- **Recheck** (`Session:RecheckInterval`, 15 min, a tenant only shorter): the refresh token is the question whether the user may still sign in, not a way to call other APIs, so no access token is kept. The new ID token brings the roles of now; a refusal ends the session. Windows: the same question to the directory (`IWindowsDirectory`).
- No answer ends nothing: an outage at the provider would sign everybody out. It is logged, and `AbsoluteLifetime` is the limit.
- Two instances at once: the refresh lock is a lease in the session store, which a cache cannot make atomic. So the instance that is refused waits for the answer of the other before it ends the session.
- Roles that change by a recheck end no session, unlike a change by an administrator: they come from the session itself.
- **Logout by the provider**: a `sid` has an entry with its sessions; removing it ends them. A `sub` alone gets one time stamp. Such a session shows as open in the list until its next request.
- **Every session is tracked**: users without a stored user (Windows) in `bff.UserSessions` of the SQL Server store.
- **Another password** ends the connected applications too, by default; a lockout ends nothing, else anybody could sign a user out. Personal keys go on: their user made them for work without a password.

Amendment (#424, owner decision 2026-12-25), replaces the step-up part below:
- **Sign-in requirements**: a role, permission, part of the app or action can need a second step, a recent sign-in or a certain scheme. `RequireRecentSignIn` is one case of it. Not met = an extra sign-in step (401 with what is needed), no refusal; several: all must be met, in one step.
- **The app sets the minimum in code; a tenant may ask more in a settings screen, never less.** Every level is added to the one above, so a stored value cannot loosen anything.
- What the provider reports counts, not what was asked of it. It reports nothing: not met, and the message says why. Trusting the request would make a provider that ignores it a way around.
- Who has no second step yet sets it up during the sign-in, before there is a session: afterwards would leave a door open.
- An administrator changes the requirements only with a second step of their own: proof that it works, so nobody locks the last administrator out.
- An access token proves no sign-in: it never meets a requirement. A login on the user's own device for one action of an AI client (OAuth device flow) is its own step (#520).
- The session keeps the roles by name for this, next to the permissions.

## Context
- Users expect an installed web app to behave like a native one: no sign-in every morning, yet a stolen laptop or a fired employee must lose access.
- ADR-0026 keeps the session in the cookie (30 min idle, 8 h absolute, browser-session cookie) with no refresh token; the shell also signs out after 30 min idle. Nothing can end a session early, and IdP roles refresh only at the next sign-in (ADR-0036).
- An expired session mid-edit sends the tab to the login page and loses the form (#35).
- The template ships no manifest and no service worker (ADR-0046 left a `refreshApp` hook for one).
- Guiding rule: less code for client apps, room to customise, no over-engineering.

## Decision
- **Server-side session store** (native `CookieAuthenticationOptions.SessionStore`): `AddModeratoBff()` always sets `BffTicketStore : ITicketStore`; the cookie carries only the session key (256-bit random, new on every sign-in; a step-up sign-in removes the old entry). The ticket is serialized and encrypted with `IDataProtector` (purpose `Moderato.Bff.Session`): the cache never holds tokens in plain text. The store uses a keyed `IDistributedCache` (`BffDefaults.SessionStoreKey`) and key prefix `bff:`, so the app's own cache (HybridCache) never lands in it. `Moderato.AspNetCore.Bff.SqlServer`: `AddModeratoBffSqlServerSessionStore("<connection>")` (SQL Server cache, table `bff.Sessions`) + `BffSessionStoreMigrations.MigrateUp` for the Migrator; Redis or own = another keyed cache. In-memory is refused outside Development/Testing.
- **Cookie**: `__Host-` name, HttpOnly, Secure, SameSite=Strict, path `/`, now **persistent**; the OIDC correlation/nonce cookies keep the handler's defaults (the cross-site callback needs only them).
- **Lifetimes** (`Moderato:Bff`): `IdleTimeout` 30 days (sliding), `AbsoluteLifetime` 90 days (ticket property checked in `OnValidatePrincipal`, as today); the store entry expires with the ticket.
- **Tokens server side**: `SaveTokens`, `offline_access`. An expired access token is refreshed in `OnValidatePrincipal` and the rotated refresh token stored. Tokens live in their own store entry that only a refresh writes (a sliding renew never overwrites a rotated token, which IdP reuse detection would punish); the refresh lock is per instance, and on `invalid_grant` the entry is re-read first (another instance may have rotated). `invalid_grant` otherwise = revoked at the IdP → session ends, so an IdP password change or disable ends it within one access-token lifetime. A new ID token refreshes the IdP roles. Downstream calls: `HttpContext.GetTokenAsync("access_token")`.
- **Silent re-login**: `/bff/login` (OIDC) first sends `prompt=none`; `login_required`, `interaction_required`, `consent_required` or `account_selection_required` retries once interactively. Windows is silent already; local accounts show the sign-in page.
- **Revocation** (`IBffSessionRevoker`, checked in `OnValidatePrincipal`, lookups cached ≤ 1 min; markers live at least `AbsoluteLifetime`):
  - Logout removes the store entry. **Sign out everywhere**: `/bff/logout?…&everywhere=true` (same session-id check) → `RevokeAllAsync(sub)`, a per-user marker; older sessions are rejected.
  - **Back-channel**: `POST /bff/backchannel-logout`, exempt from the CSRF header; logout token validated (signature, no `alg: none`, `typ` `logout+jwt`, issuer, audience, fresh `iat`, `events`, no `nonce`, `sid` or `sub`) → marks the IdP session (`sid`, kept in the session) or the user.
  - **Front-channel** (Entra ID sends only this): `GET /bff/frontchannel-logout?iss=&sid=` marks that IdP session only when `iss` matches; without `sid` nothing.
  - App code calls `RevokeAllAsync` (role change). Local-account password change and security stamp: #167; database roles: role refresh of #123.
- **Step-up**: `.RequireRecentSignIn(TimeSpan maxAge, string? acr = null)`, an authorization requirement on the session's `auth_time` (and `acr`); fails as 401 `bff.recent-sign-in-required` (`maxAge`, `acr`). The shell re-signs in (`/bff/login?maxAge=&acr=` → `max_age`, `acr_values`; local: the form). The callback checks `auth_time`/`acr` itself (an IdP may ignore `acr_values`) and fails with `bff.sign-in-failed` instead of looping. No `auth_time` = not recent.
- **Shell**: session check = `GET /bff/user` on tab visible/online and every API 401 (no new endpoint or timer). Gone → **session-expired dialog** over the page; "Sign in" opens `/bff/login?returnUrl=/bff/signed-in` in a new tab, which posts on `BroadcastChannel('moderato-session')` and closes; all tabs reload the user, and reset every cached query when it is another user or tenant (#194). Network error = offline. Shell idle sign-out (`idleTimeoutMinutes`) defaults to off.
- **PWA in the template**: `manifest.webmanifest` (icons incl. maskable, `standalone`), apple-touch-icon; offline app shell via `vite-plugin-pwa` (Workbox precache, `registerType: 'prompt'`, `navigateFallbackDenylist`: `/bff/`, the API, `/signin-oidc`, `/signout-*`); `main.tsx` passes its update as `refreshApp` (ADR-0046). CSP unchanged (`worker-src` falls back to `script-src 'self'`).
- **iOS**: an installed PWA has its own cookie jar (sign in once inside it); a new tab opens outside it, so in standalone mode the shell re-signs in the same window (unsaved-changes prompt still guards).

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
- `feat(bff): Entra ID authentication context (claims challenge) for step-up` (Entra uses `claims`, not `acr_values`).
- `feat(shell): keep unsaved form input across a same-window re-login` (iOS standalone PWA).
- `feat(templates): push notifications and background sync for the PWA`: push done in #176 (`public/sw.js`, `<PushToggle />`, ADR-0071); background sync not decided, only when an app needs it.
