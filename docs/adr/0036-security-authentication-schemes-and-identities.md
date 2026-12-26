# ADR-0036: Authentication schemes, logins, one role source

Accepted · security · 2026-12-16

Amended by ADR-0062 (#229): ASP.NET Core Identity stores the app users of every scheme; the client app chooses the user scope (per tenant or across tenants) · 2026-12-25 (#240): invitations · 2026-12-26 (#232, #248): stored passwords · 2026-12-26 (#231): a known address, merging

## In short
- Several ASP.NET Core **sign-in schemes** per app: `oidc` (Entra ID, External ID, Google), `windows` (Negotiate), `local` (Identity), `persona` (test environments only) or none.
- Every scheme ends in the one BFF cookie: ADR-0026 stays the session mechanism.
- One person = one **app user** with 0..n logins; the session `sub` is the app user id. Logins are added explicitly; merging is admin or self-service and audited; email matching only opt-in and verified (account takeover).
- **One role source** per app (`IRoleSource`: claims, groups, database, own); roles belong to the app user; external values map explicitly, unmapped grants nothing. Claim roles refresh at the next sign-in; group/database/own sources also on an interval or every request.
- A sign-in policy per scheme decides who may sign in (`Open`, `InviteOnly`, `Rule`, own).
- Other modules key on the app user id and follow identity events (`AppUsersMerged`, …), never its tables.
- No Keycloak: the fake OIDC provider (`FakeOidcProvider`, a process) reads `personas.json` for E2E; integration tests use the `persona` scheme. Template `--auth` is required, no default.
- Why: who signs in and where roles come from are business decisions per app; one role source keeps roles auditable.

## Context
- Moderato builds custom software: company accounts (Entra ID), customer sign-up (Entra External ID, Google, in-app accounts), on-prem Windows/AD, apps without sign-in. ADR-0026 assumed one OIDC provider and IdP roles mapped in configuration.
- One person may sign in several ways; roles and permissions must not depend on which way (#96).
- Who may sign in, where roles come from and how users relate to tenants differ per app: business decisions, not framework defaults.
- Keycloak costs 30 s and ≈ 550 MiB locally (ADR-0017) for what a fake OIDC provider does in tests (#95).

## Decision
**Schemes:** ASP.NET Core handlers only, several per app, each a named *sign-in scheme* (`Moderato:Identity:Schemes:<name>`).

|Kind|Handler|Covers|
|-|-|-|
|`oidc`|`AddOpenIdConnect` (code + PKCE, ADR-0026), one scheme per provider|Entra ID, Entra External ID, Google, any OIDC provider|
|`windows`|`AddNegotiate` (Kerberos/NTLM)|Windows/on-prem AD|
|`local`|ASP.NET Core Identity (`SignInManager`, passwords, passkeys)|In-app accounts|
|`persona`|Moderato test scheme (below)|Test environments only|
|none|No scheme registered|Apps without sign-in; endpoints `AllowAnonymous`|

**Session (amends ADR-0026):** the BFF cookie stays the only session for SPAs. Every sign-in scheme ends in the same `__Host-bff` cookie (`SignInScheme` = BFF cookie); Negotiate and Identity are challenged once at `/bff/login?scheme=<name>`, never per request. `GET /bff/schemes` lists the enabled schemes for the shell's sign-in page. `JwtBearer` stays for clients hosted elsewhere.

**Logins → app user** (terms: `docs/GLOSSARY.md`):
- A *login* is one way to sign in: ASP.NET Core Identity's `UserLoginInfo` (`LoginProvider` = scheme + issuer, `ProviderKey` = subject: `sub` default, `oid` for Entra ID, SID for Windows, Identity user id for `local`). Unique; belongs to one app user. An app user has 0..n logins.
- App users and their logins live in the identity module (#83). The session's `sub` is the **app user id**, not the provider key (ADR-0024's current user = app user).
- A signed-in user adds another login explicitly (`/bff/login/add?scheme=<name>`, like `UserManager.AddLoginAsync`) and may remove one. Never add a login on matching email.
- The session remembers the scheme of the current login; `/bff/logout` signs out the BFF cookie and that scheme only (`SignOutAsync(<scheme>)`, its `id_token_hint` for OIDC). Other logins have no session to end.
- `local` keeps ASP.NET Core Identity's own tables for credentials; it is a login like any other.

**Merging app users:** two accounts of the same person become one app user.
- How: admin action, or self-service by signing in with both accounts (the second via `/bff/login/add`, which then offers the merge). Per app: allowed or not, and who may merge (`Moderato:Identity:Merge`).
- Effect: all logins, roles and references move to the *surviving user*; the *merged user* is retired (its id is kept as an *alias* that resolves to the surviving user, never reused). Audited (who, when, surviving id, merged id).
- Matching on the same username/email: **opt-in per app** (`Moderato:Identity:Match`), only as a verified step (e.g. `email_verified` from an issuer the app trusts, or a confirmation mail), never automatic: account takeover through an unverified or reused email.

**App-user-owned domain objects in other modules** (e.g. a Lessons module's `Student`):
- The identity module publishes integration events via the outbox (ADR-0019):

|Event|Wire name|Payload|
|-|-|-|
|`AppUserCreated`|`identity.app-user-created.v1`|app user id|
|`LoginAdded` · `LoginRemoved`|`identity.login-added.v1` · `identity.login-removed.v1`|app user id, login provider|
|`AppUsersMerged`|`identity.app-users-merged.v1`|surviving app user id, merged app user id|
|`AppUserRolesChanged`|`identity.app-user-roles-changed.v1`|app user id, roles|

- Modules key their own domain object on the app user id and re-point references on `AppUsersMerged`, idempotently (a redelivered or replayed event changes nothing). They never read the identity module's tables (ADR-0001).
- **Custom resolution:** `IAppUserResolver`, registered explicitly (no scanning), resolves (finds or creates) the app user for a sign-in whose login is unknown (e.g. match a Student number claim), always within the sign-in policy:
```csharp
public interface IAppUserResolver   // Moderato.AspNetCore.Identity
{
    ValueTask<AppUserId?> ResolveAsync(UserLoginInfo login, ClaimsPrincipal signIn, CancellationToken ct);
}
builder.AddModeratoIdentity(i => i.UseAppUserResolver<StudentNumberResolver>());
```

**Roles: one role source per app/environment (`Moderato:Identity:RoleSource`), registered explicitly, no scanning:**
```csharp
public interface IRoleSource   // Moderato.AspNetCore.Identity
{
    ValueTask<IReadOnlyList<string>> GetRolesAsync(AppUserId user, ClaimsPrincipal signIn, CancellationToken ct);
}
builder.AddModeratoIdentity(i => i.UseRoleSource<DatabaseRoleSource>());   // or Claims, Groups, own type
```

|Source|Roles from|
|-|-|
|`ClaimsRoleSource`|ID token claims of the sign-in, from the schemes the app lists (`RoleSource:Schemes`; claims of other schemes are ignored)|
|`GroupRoleSource`|Windows token groups or LDAP (`System.DirectoryServices.Protocols`)|
|`DatabaseRoleSource`|App user roles in the identity module, managed in the app|
|Own type|Anything else (HR system, …)|

- Roles belong to the app user, never to a login: every login gets the same roles. External roles (claims, groups) are **copied onto the app user at each sign-in** through a listed scheme, so the app user's other logins get them too; a change publishes `AppUserRolesChanged`.
- **Role map** external claims/groups → Moderato roles: explicit configuration per app/tenant (`Moderato:Identity:RoleMap`); unmapped values grant nothing.
- **Provisioning + periodic sync** (optional): a scheduled job syncs users and groups from the directory (Entra ID via Microsoft Graph, LDAP) into app users and their roles, so roles are current before a sign-in.
- **Refresh** per app (`Moderato:Identity:RoleRefresh`), through cookie re-validation (`CookieAuthenticationEvents.OnValidatePrincipal`, like Identity's security stamp):

|Mode|Group, database and own sources re-checked|
|-|-|
|`Interval` (default)|At sign-in + every `RoleRefreshInterval` (default 15 min)|
|`EveryRequest`|On every request, for apps that need it|

- **Claim roles refresh at the next sign-in only:** the BFF keeps no access or refresh token (ADR-0026), so there is nothing to re-ask the IdP with. Amended 2026-12-17 (ADR-0047): OIDC sessions keep a refresh token server side; a new ID token at refresh refreshes the claim roles. An app that needs faster revocation uses directory sync or a database source, or a shorter session lifetime.
- A change to database roles invalidates the user's cached roles: it takes effect at the next validation (the next request with `EveryRequest`, within the interval otherwise). Roles → permissions through the role providers of ADR-0039 (#71; Code/Configuration/Database); ADR-0026's `RolePermissions` becomes the Configuration provider.

**Who may sign in: a sign-in policy per sign-in scheme (`Schemes:<name>:SignIn`), checked when the login is unknown and on every sign-in (disabled user → refused):**

|Policy|First sign-in|
|-|-|
|`Open`|Creates the user with `DefaultRoles`|
|`InviteOnly`|Only a pre-added user or an *invitation* (single-use token that creates the user); otherwise refused|
|`Rule`|Creates the user when claims/groups match (issuer/tenant `tid`, group, verified email domain); else refused|
|Own `ISignInPolicy`|App logic|

- User ↔ tenant (one, several, switchable) is per app and comes from the app user's tenant membership in the identity module, never directly from an IdP claim: Google, Windows and local logins carry no tenant. An IdP claim (`tid`) is only an input to a `Rule` policy or an `IAppUserResolver`. ADR-0024's tenant claim in the session is filled from that membership.

**Persona test login:**
- `personas.json` in the app: `{ id, name, tenant, tenantId, roles[] }` per persona (`tenant` the slug, `tenantId` the GUID of the claim, ADR-0064); roles taken from the file, bypassing the role source.
- `Moderato:Identity:Personas:Environments` (default `["Development", "Testing"]`; `Testing` is Moderato's environment name for automated tests, not a .NET built-in) lists where it runs; enabled in any other environment → the host refuses to start. Not registered → no endpoint.
- A persona is a login like any other (provider `persona`, key = persona id).
- **Which tests use what:** integration tests (`WebApplicationFactory`) sign in through the `persona` scheme, no browser; E2E signs in through the fake OIDC provider below, so the real code flow runs. Both read the same `personas.json`.

**Local OIDC provider:** no Keycloak (amends ADR-0017). The fake OIDC provider (`FakeOidcProvider` in `Moderato.Testing.Integration`, #95) runs as a process (`dotnet run --project tools/FakeOidc`, as in Ticketing) or as a compose service; it reads the same `personas.json` and serves the real code flow (port 5290, Development/Testing only). E2E signs in through it. The devcontainer runs no containers (ADR-0017), so it is not a sidecar there. An app that needs Keycloak adds it itself; the template's Keycloak profile (`templates/app/compose.yaml`) is removed by #100.

**Template:** `dotnet new moderato-app --auth fake|oidc|windows|local|none` (`fake`: the fake OIDC provider only, no production authority, so the host refuses to start outside Development/Testing until a provider is chosen; `windows`: Negotiate next to the fake provider in Development/Testing, the only sign-in without `Moderato:Bff:Authority`; `local`: ASP.NET Core Identity accounts in the identity module next to the fake provider in Development/Testing, the only sign-in without `Moderato:Bff:Authority`): `--auth` is **required**, no default; without it the template refuses to generate with an error listing the choices. It adds the handler, configuration and (`local`) the identity module (#161; its store for windows: #165); later changes follow the skill like any app change (more schemes, other role source).

**Local sign-in (2026-12-17, #161):** the BFF serves a minimal sign-in form at `/bff/login/local` (antiforgery token, no script, never framed); its post checks the password with `SignInManager.CheckPasswordSignInAsync` (Identity's lockout and options) and signs the BFF cookie, never Identity's own cookies; every failure gives one message (no account enumeration). Amended 2026-12-23 (#191): the post enforces two attempt limits itself, not through the host's rate limiter: strict per IP + user name, wide per IP. Until the app users (#123) take it over, the session `sub` is the Identity user id, as `windows` uses the SID. Register and password reset are app endpoints on `UserManager`; no framework UI yet. The credentials live in the identity module (`Moderato.Modules.Identity`): Identity's EF Core user store (`IdentityUserContext`: accounts, claims, logins, tokens; no Identity roles) in schema `identity`, FluentMigrator migrations like every module; its logins table is where #165 puts windows logins.

**Amended 2026-12-24 (#237, #182):** the form is gone; local accounts sign in on the pages of ADR-0069 and the server keeps the steps (`/bff/sign-in`). A one-time password must be replaced before there is a session. The Migrator adds the first admin of an app with local accounts from secret settings, only while there is none.

**Amended 2026-12-25 (#240):** invitations exist, as an opt-in feature of the identity module (`AddInvitations`, package `Moderato.Modules.Identity.AccountMail`).

**Amended 2026-12-26 (#167):** `local` accounts can have a second step (`AddTwoFactor`) and passkeys (`AddPasskeys`), two opt-in packages (ADR-0063). The app chooses, without defaults: how a passkey counts (the whole sign-in, or the second step) and the ways back after a lost phone (recovery codes, reset by an administrator, by mail, by phone with an own sender). A way that is not chosen does not exist in the API. After a reset all sessions end and the user sets up a new second step before the next session. Password and second step both by mail: allowed, with a warning at start, because that is the choice of the app.
- An administrator invites a mail address with roles, on the tenant (or app) or on a unit; the checks are those of giving a role. The link works once, for one account, and expires (7 days, the app can change it).
- The app chooses who can accept: only a sign-in with the verified invited address (recommended), or anyone with the link. No default: the app does not start without the choice.
- Accepting creates the app user in the tenant of the invitation with its roles, in one transaction with the end of the link; whatever the sign-in policy says. With roles from the provider it only lets the person in. A local account is created on the page of the link.
- Only the hash of the token is stored; the token is in the fragment of the link and in no log. Every link that does not work gives one answer.
- Inviting gives access: the framework marks it `[OnlyInApp]` itself (an exception to ADR-0067, where the app decides).

**Amended 2026-12-26 (#232, #248): stored passwords**
- A stolen database alone must not be enough to crack passwords: Argon2id with a salt per user and one pepper per app and environment, from a secret store through a native configuration provider. PBKDF2 is the choice for FIPS. Costs: OWASP's minimum.
- It is an `IPasswordHasher` of ASP.NET Core Identity, so every existing path and the rehash at the next sign-in stay Identity's. The hash is a PHC string; the version of the pepper is its `keyid`, so no column and no migration.
- No default pepper: the host with local accounts does not start without one, nor with stored passwords whose pepper is unknown. Giving one up is a setting (`RetiredPeppers`), never silent.
- Argon2id: `BouncyCastle.Cryptography` (MIT, maintained, managed code, has Argon2's secret key; MailKit already brings it). Not `Konscious` (its synchronous call starves the thread pool: 200 hashes, 100 at once, did not finish in our test; BouncyCastle needed 14 s) or `NSec` (libsodium: native binaries, no secret key).
- Breached passwords: off until the app chooses the list inside the package, Have I Been Pwned (5 characters of a SHA-1 hash) or both. A service that does not answer never stops a password change.

**Amended 2026-12-26 (#231):** more logins per user, and merging. Replaces "never add a login on matching email" and `Moderato:Identity:Match` and `:Merge`.
- A new login with the address of a user of the tenant: the app chooses per provider, no default (`WhenEmailIsKnown`): refuse, a code to the known address, a sign-in with the old login, both of these, or automatic.
- Every way needs an address that is verified on both sides and one enabled user with it; else it is refused, without a second user. Automatic only per provider: who controls the address at that provider gets the account.
- Adding, removing and merging are the opt-in feature `AddLoginLinks()`, merging with `AllowMerging()` (package `Moderato.Modules.Identity.AccountMail`): every added login gives the person a mail.
- A merge stays within one tenant (ID-D12). Logins, roles and sign-in history move; sessions, connected applications and personal keys of the merged user end. Its row stays, blocked, with the id of the surviving user. No alias at sign-in is needed: the logins themselves moved.
- An administrator never merges the own account, and needs the permissions of both users. Critical actions: `[OnlyInApp]`.

**No sign-in (2026-12-17, #163):** chosen at generation, never probed at runtime. The web app starts with `startApp({ signIn: false })`: no BFF client, no `/bff` calls, no idle sign-out, no user menu; `useAuth()` throws, client permission checks pass (the anonymous API decides). Use cases: `moderato-feature --allow-anonymous` writes `AllowAnonymous()` instead of `RequireAuthorization(<permission>)` (an item template cannot read the app's `--auth`); the app's convention test `ServingWithoutSignIn` fails on an app module endpoint that requires authorization. Not a host-wide `AllowAnonymous()` on the module group: it would open framework module endpoints (audit records) to everyone; those keep their permission and answer 401/403 as Problem Details, through `AddModeratoNoSignIn` (one scheme that never signs in; without a scheme an anonymous call fails with 500).

## Rejected
|Alternative|Why|
|-|-|
|One scheme per app|Employees + customers in one app is common|
|IdP roles only|Google, in-app and Windows sign-ins carry no app roles; customer apps manage roles themselves|
|Several role sources merged|Conflicts and unclear authority; one role source is auditable|
|Keycloak in every app|Heavy (ADR-0017); the fake provider tests the same flow|
|Keep the IdP's refresh token to re-check claim roles|More server-side state and secrets (ADR-0026 keeps none); next sign-in, directory sync or a database source cover it|
|Duende IdentityServer/BFF|Paid (ADR-0006)|
|Add a login or merge app users automatically on email/username for every provider (2026-12-26: per provider the app may choose it)|Account takeover through an unverified or reused email|
|Modules read the identity module's users|Couples modules to its tables (ADR-0001); events keep them independent|
|ASP.NET Core Identity as the user store for every scheme|Password stack and tables in apps that only use Entra ID or Windows|

## Consequences
- ADR-0026 stays the session mechanism; amended: several schemes, app user id as `sub`, role source + role providers instead of `RolePermissions` only, no Keycloak. ADR-0017: the fake OIDC provider (process or compose service) instead of Keycloak.
- To build: `/bff/schemes`, `/bff/login/add`, logins + sign-in policies + `IRoleSource` + role map + role refresh/cache invalidation + directory sync job (with #83), merge (admin + self-service, audit), opt-in verified matching, `AppUserCreated`/`LoginAdded`/`LoginRemoved`/`AppUsersMerged`/`AppUserRolesChanged` events, `IAppUserResolver`, persona scheme + start-up guard, fake OIDC provider wiring in the template, template `--auth`, `security` skill and `Moderato.AspNetCore.Bff.md`.
- Questions the analysis module (Factory) asks per app:
  1. Which sign-in schemes (Entra ID, Entra External ID, Google, other OIDC, Windows, in-app accounts, passkeys, none)?
  2. Per scheme: who may sign in (open + default roles, invite/pre-added only, rule on organisation/groups/claims/email domain, other)?
  3. Which role source, per environment (IdP claims, AD/LDAP groups, managed in the app, other)?
  4. Built-in roles and their permissions; may admins or tenants add roles?
  5. May one person have several logins; who may add or remove one (self, admin)?
  6. Users and tenants: single-tenant, one tenant per user, several with switching; who assigns?
  7. Self-service: registration, password reset, account deletion, profile?
  8. Which environments accept persona login, and which personas?
  9. Session lifetime (idle, absolute); role refresh interval or every request?
  10. May accounts be merged; who may merge (self-service, admin)?
  11. Match accounts on verified email/username (opt-in), and which issuers are trusted for it?
  12. Which modules own domain objects keyed on the app user (e.g. Student), and is an `IAppUserResolver` needed (which claim)?
