# ADR-0036: Authentication schemes, linked identities, one leading role source

Proposed · security · 2026-12-16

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

**Identities → app user:**
- An *external identity* is `(scheme, issuer, subject)`; subject claim per scheme (`sub` default, `oid` for Entra ID, SID for Windows, Identity user id for `local`). Unique; links to one app user. A user has 0..n identities.
- Users and identity links live in the identity module (#83). The session's `sub` is the **app user id**, not the IdP subject (ADR-0024's current user = app user).
- A signed-in user links another identity explicitly (`/bff/link?scheme=<name>`). Never auto-link on matching email.
- `local` keeps ASP.NET Core Identity's own tables for credentials; its user is linked like any external identity.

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
|`DatabaseRoleSource`|User-role links in the identity module, managed in the app|
|Own type|Anything else (HR system, …)|

- Roles belong to the app user: every scheme gets the same roles. External roles (claims, groups) are **copied onto the app user at each sign-in** through the leading scheme, so other linked schemes get them too.
- **Mapping** external claims/groups → Moderato roles: explicit configuration per app/tenant (`Moderato:Identity:RoleMap`); unmapped values grant nothing.
- **Provisioning + periodic sync** (optional): a scheduled job syncs users and groups from the directory (Entra ID via Microsoft Graph, LDAP) into app users and role links, so roles are current before a sign-in.
- **Refresh** per app (`Moderato:Identity:RoleRefresh`):

|Mode|External roles re-checked|
|-|-|
|`Interval` (default)|At sign-in + every `RoleRefreshInterval` (default 15 min) through cookie re-validation|
|`EveryRequest`|On every request, for apps that need it|

- Roles managed in the database take effect immediately: a change invalidates the user's cached roles. Roles → permissions through the role providers of #71 (Code/Configuration/Database); ADR-0026's `RolePermissions` becomes the Configuration provider.

**Who may sign in: a sign-in policy per sign-in method (scheme, `Schemes:<name>:SignIn`), checked when no link exists yet and on every sign-in (disabled user → refused):**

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
- A persona is linked like any identity (`persona`, `local`, persona id).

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
|Auto-link identities on email|Account takeover through an unverified or reused email|
|ASP.NET Core Identity as the user store for every scheme|Password stack and tables in apps that only use Entra ID or Windows|

## Consequences
- ADR-0026 stays the session mechanism; amended: several schemes, app user id as `sub`, role source + role providers instead of `RolePermissions` only, no Keycloak. ADR-0017: sidecar fake provider instead of Keycloak in compose.
- To build: `/bff/schemes`, `/bff/link`, identity links + sign-in policies + `IRoleSource` + role map + role refresh/cache invalidation + directory sync job (with #83), persona scheme + start-up guard, sidecar, template `--auth`, `security` skill and `Moderato.AspNetCore.Bff.md`.
- Questions the analysis module (Factory) asks per app:
  1. Which sign-in schemes (Entra ID, Entra External ID, Google, other OIDC, Windows, in-app accounts, passkeys, none)?
  2. Per scheme: who may sign in (open + default roles, invite/pre-added only, rule on organisation/groups/claims/email domain, other)?
  3. Which role source leads, per environment (IdP claims, AD/LDAP groups, managed in the app, other)?
  4. Built-in roles and their permissions; may admins or tenants add roles?
  5. May one person link several identities; who may link or unlink (self, admin)?
  6. Users and tenants: single-tenant, one tenant per user, several with switching; who assigns?
  7. Self-service: registration, password reset, account deletion, profile?
  8. Which environments accept persona login, and which personas?
  9. Session lifetime (idle, absolute); role refresh interval or every request?
