# ADR-0036: Authentication schemes, logins, one leading role source

Proposed · security · 2026-12-16

## In short
- Several ASP.NET Core **sign-in schemes** per app: `oidc` (Entra ID, External ID, Google), `windows` (Negotiate), `local` (Identity), `persona` (test environments only) or none.
- Every scheme ends in the one BFF cookie: ADR-0026 stays the session mechanism.
- One person = one **app user** with 0..n logins; the session `sub` is the app user id. Logins are added explicitly; merging is admin or self-service and audited; email matching only opt-in and verified (account takeover).
- **One leading role source** per app (`IRoleSource`: claims, groups, database, own); roles belong to the app user; external values map explicitly, unmapped grants nothing.
- A sign-in policy per scheme decides who may sign in (`Open`, `InviteOnly`, `Rule`, own).
- Other modules key on the app user id and follow identity events (`AppUsersMerged`, …), never its tables.
- No Keycloak: a fake OIDC provider sidecar reads `personas.json`. Template `--auth` is required, no default.
- Why: who signs in and where roles come from are business decisions per app; one leading source keeps roles auditable.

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
|`local`|ASP.NET Core Identity (`SignInManager`, passwords, passkeys where the Identity version supports them)|In-app accounts|
|`persona`|Moderato test scheme (below)|Test environments only|
|none|No scheme registered|Apps without sign-in; endpoints `AllowAnonymous`|

**Session (amends ADR-0026):** the BFF cookie stays the only session for SPAs. Every sign-in scheme ends in the same `__Host-bff` cookie (`SignInScheme` = BFF cookie); Negotiate and Identity are challenged once at `/bff/login?scheme=<name>`, never per request. `GET /bff/schemes` lists the enabled schemes for the shell's sign-in page. `JwtBearer` stays for clients hosted elsewhere.

**Logins → app user** (terms: `docs/GLOSSARY.md`):
- A *login* is one way to sign in: ASP.NET Core Identity's `UserLoginInfo` (`LoginProvider` = scheme + issuer, `ProviderKey` = subject: `sub` default, `oid` for Entra ID, SID for Windows, Identity user id for `local`). Unique; belongs to one app user. An app user has 0..n logins.
- App users and their logins live in the identity module (#83). The session's `sub` is the **app user id**, not the provider key (ADR-0024's current user = app user).
- A signed-in user adds another login explicitly (`/bff/login/add?scheme=<name>`, like `UserManager.AddLoginAsync`) and may remove one. Never add a login on matching email.
- `local` keeps ASP.NET Core Identity's own tables for credentials; it is a login like any other.

**Merging app users:** two accounts of the same person become one app user.
- How: admin action, or self-service by signing in with both accounts (the second via `/bff/login/add`, which then offers the merge). Per app: allowed or not, and who may merge (`Moderato:Identity:Merge`).
- Effect: all logins, roles and references move to the surviving user; the merged user is retired (its id is kept as an alias, never reused). Audited (who, when, surviving id, merged id).
- Matching on the same username/email: **opt-in per app** (`Moderato:Identity:Match`), only as a verified step (e.g. `email_verified` from an issuer the app trusts, or a confirmation mail), never automatic: account takeover through an unverified or reused email.

**App-user-owned domain objects in other modules** (e.g. a Lessons module's `Student`):
- The identity module publishes integration events via the outbox (ADR-0019):

|Event|Payload|
|-|-|
|`AppUserCreated`|app user id|
|`LoginAdded` · `LoginRemoved`|app user id, login provider|
|`AppUsersMerged`|surviving app user id, merged app user id|
|`AppUserRolesChanged`|app user id, roles|

- Modules key their own domain object on the app user id and re-point references on `AppUsersMerged`, idempotently (a redelivered or replayed event changes nothing). They never read the identity module's tables (ADR-0001).
- **Custom resolution:** `IAppUserResolver`, registered explicitly (no scanning), resolves (finds or creates) the app user for a sign-in whose login is unknown (e.g. match a Student number claim), always within the sign-in policy:
```csharp
public interface IAppUserResolver   // Moderato.AspNetCore.Identity
{
    ValueTask<AppUserId?> ResolveAsync(UserLoginInfo login, ClaimsPrincipal signIn, CancellationToken ct);
}
builder.AddModeratoIdentity(i => i.UseAppUserResolver<StudentNumberResolver>());
```

**Roles: one leading source per app/environment (`Moderato:Identity:RoleSource`), registered explicitly, no scanning:**
```csharp
public interface IRoleSource   // Moderato.AspNetCore.Identity
{
    ValueTask<IReadOnlyList<string>> GetRolesAsync(AppUserId user, ClaimsPrincipal signIn, CancellationToken ct);
}
builder.AddModeratoIdentity(i => i.UseRoleSource<DatabaseRoleSource>());   // or Claims, Groups, own type
```

|Source|Roles from|
|-|-|
|`ClaimsRoleSource`|ID token claims of the leading scheme|
|`GroupRoleSource`|Windows token groups or LDAP (`System.DirectoryServices.Protocols`)|
|`DatabaseRoleSource`|App user roles in the identity module, managed in the app|
|Own type|Anything else (HR system, …)|

- Roles belong to the app user, never to a login: every login gets the same roles. External roles (claims, groups) are **copied onto the app user at each sign-in** through the leading scheme, so the app user's other logins get them too; a change publishes `AppUserRolesChanged`.
- **Mapping** external claims/groups → Moderato roles: explicit configuration per app/tenant (`Moderato:Identity:RoleMap`); unmapped values grant nothing.
- **Provisioning + periodic sync** (optional): a scheduled job syncs users and groups from the directory (Entra ID via Microsoft Graph, LDAP) into app users and their roles, so roles are current before a sign-in.
- **Refresh** per app (`Moderato:Identity:RoleRefresh`):

|Mode|External roles re-checked|
|-|-|
|`Interval` (default)|At sign-in + every `RoleRefreshInterval` (default 15 min) through cookie re-validation|
|`EveryRequest`|On every request, for apps that need it|

- Roles managed in the database take effect immediately: a change invalidates the user's cached roles. Roles → permissions through the role providers of #71 (Code/Configuration/Database); ADR-0026's `RolePermissions` becomes the Configuration provider.

**Who may sign in: a sign-in policy per sign-in method (scheme, `Schemes:<name>:SignIn`), checked when the login is unknown and on every sign-in (disabled user → refused):**

|Policy|First sign-in|
|-|-|
|`Open`|Creates the user with `DefaultRoles`|
|`InviteOnly`|Only a pre-added user or an invitation token; otherwise refused|
|`Rule`|Creates the user when claims/groups match (issuer/tenant `tid`, group, verified email domain); else refused|
|Own `ISignInPolicy`|App logic|

- User ↔ tenant (one, several, switchable) is per app; ADR-0024's tenant claim stays the default until the app decides otherwise.

**Persona test login:**
- `personas.json` in the app: `{ id, name, tenant, roles[] }` per persona; roles taken from the file, bypassing the role source.
- `Moderato:Identity:Personas:Environments` (default `["Development", "Testing"]`) lists where it runs; enabled in any other environment → the host refuses to start. Not registered → no endpoint.
- A persona is a login like any other (provider `persona`, key = persona id).

**Local OIDC provider:** no Keycloak (amends ADR-0017). The fake OIDC provider (`FakeIdentityProvider`, moved to `Moderato.Testing.Integration`, #95) runs as a devcontainer sidecar, reads the same `personas.json` and serves the real code flow; E2E-fast signs in through it. An app that needs Keycloak adds it itself.

**Template:** `dotnet new moderato-app --auth oidc|windows|local|none`: `--auth` is **required**, no default; without it the template refuses to generate with an error listing the choices. It adds the handler, configuration and (except `none`) the identity module; later changes follow the skill like any app change (more schemes, other role source).

## Rejected
|Alternative|Why|
|-|-|
|One scheme per app|Employees + customers in one app is common|
|IdP roles only|Google, in-app and Windows sign-ins carry no app roles; customer apps manage roles themselves|
|Several role sources merged|Conflicts and unclear authority; one leading source is auditable|
|Keycloak in every app|Heavy (ADR-0017); the fake provider tests the same flow|
|Duende IdentityServer/BFF|Paid (ADR-0006)|
|Add a login or merge app users automatically on email/username|Account takeover through an unverified or reused email|
|Modules read the identity module's users|Couples modules to its tables (ADR-0001); events keep them independent|
|ASP.NET Core Identity as the user store for every scheme|Password stack and tables in apps that only use Entra ID or Windows|

## Consequences
- ADR-0026 stays the session mechanism; amended: several schemes, app user id as `sub`, role source + role providers instead of `RolePermissions` only, no Keycloak. ADR-0017: sidecar fake provider instead of Keycloak in compose.
- To build: `/bff/schemes`, `/bff/login/add`, logins + sign-in policies + `IRoleSource` + role map + role refresh/cache invalidation + directory sync job (with #83), merge (admin + self-service, audit), opt-in verified matching, `AppUserCreated`/`LoginAdded`/`LoginRemoved`/`AppUsersMerged`/`AppUserRolesChanged` events, `IAppUserResolver`, persona scheme + start-up guard, sidecar, template `--auth`, `security` skill and `Moderato.AspNetCore.Bff.md`.
- Questions the analysis module (Factory) asks per app:
  1. Which sign-in schemes (Entra ID, Entra External ID, Google, other OIDC, Windows, in-app accounts, passkeys, none)?
  2. Per scheme: who may sign in (open + default roles, invite/pre-added only, rule on organisation/groups/claims/email domain, other)?
  3. Which role source leads, per environment (IdP claims, AD/LDAP groups, managed in the app, other)?
  4. Built-in roles and their permissions; may admins or tenants add roles?
  5. May one person have several logins; who may add or remove one (self, admin)?
  6. Users and tenants: single-tenant, one tenant per user, several with switching; who assigns?
  7. Self-service: registration, password reset, account deletion, profile?
  8. Which environments accept persona login, and which personas?
  9. Session lifetime (idle, absolute); role refresh interval or every request?
  10. May accounts be merged; who may merge (self-service, admin)?
  11. Match accounts on verified email/username (opt-in), and which issuers are trusted for it?
  12. Which modules own domain objects keyed on the app user (e.g. Student), and is an `IAppUserResolver` needed (which claim)?
