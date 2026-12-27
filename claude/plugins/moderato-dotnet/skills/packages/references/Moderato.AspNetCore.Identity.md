# Moderato.AspNetCore.Identity

Status: app users, logins, sign-in policies, role source, role providers, role refresh, persona sign-in, more logins per user; stored by the [identity module](Moderato.Modules.Identity.md). Not yet: `windows`/`local` schemes, `Rule` policy, groups role source.

Identity building blocks on top of [`Moderato.AspNetCore.Bff`](Moderato.AspNetCore.Bff.md) (ADR-0036, ADR-0039): every sign-in becomes a *login* (`UserLoginInfo`) of an *app user*; the session's `sub` is the app user id (`AppUserId`: `[StronglyTypedId(GuidKind.V7)]`, its catalog `IdentityStronglyTypedValues` registered by `AddModeratoIdentity`); its permissions come from the one *role source* and the *role providers*. Terms: `docs/GLOSSARY.md`.

## Install
1. `<PackageReference Include="Moderato.AspNetCore.Identity" />` in the host, next to `Moderato.AspNetCore.Bff`.
2. After `builder.AddModeratoBff()`: `builder.AddIdentityModule(...)` (the app user store), then `builder.AddModeratoIdentity()` (binds `Moderato:Identity`; without a store it refuses). The pipeline is the BFF's; nothing more to map.

## Use
```csharp
builder.AddModeratoBff();
builder.AddIdentityModule(identity => identity       // the store; tests: i.UseInMemoryAppUserStore()
    .UseSqlServerConnectionString("Identity", fallbackName: "Default")
    .UseUsersPerTenant());                           // an app with tenants must choose
builder.AddModeratoIdentity(i => i
    .UseAppUserResolver<StudentNumberResolver>()     // optional: unknown login → existing app user
    .WhenEmailIsKnown(BffDefaults.OpenIdConnectScheme, KnownEmailLinking.CodeByMail)   // required, see below
    .AddRole<AdminRole>()                            // a role in code, one class each (IStaticRole)
    .AddPersonaSignIn());                            // integration tests: /bff/login?scheme=persona&persona=<id>
```
```json
"Moderato": { "Identity": {
  "Schemes": { "Moderato.Bff.OpenIdConnect": { "SignIn": "Open", "DefaultRoles": [ "customer" ] } },
  "RoleSource": { "Kind": "Claims", "Schemes": [ "Moderato.Bff.OpenIdConnect" ], "ClaimType": "roles" },
  "RoleMap": { "bank-teller": [ "teller" ] },
  "ClaimMappings": [ { "ClaimType": "groups", "Value": "<group object id>", "Role": "teller" } ],
  "RolePermissions": { "teller": [ "banking.accounts.read", "banking.accounts.open" ] } } }
```

## Sign-in
|Step|What happens|
|-|-|
|Login|OpenID Connect: provider `<scheme>\|<iss>`, key `oid` (Entra ID) else `sub`. Persona: provider `persona`, key = persona id|
|Known login|Its app user|
|Unknown login|`IAppUserResolver` (if registered) → existing enabled app user, login added (disabled: refused, no login). Else [a known address](#a-new-login-with-the-address-of-a-user) → the choice of the app. Else the scheme's sign-in policy: `Open` creates the app user with `DefaultRoles`; `InviteOnly` (default; `persona`: `Open`) refuses, except a sign-in from the link of an [invitation](Moderato.Modules.Identity.AccountMail.md#invitations) (`IAppUserInvitations`, implemented by the identity module); own `ISignInPolicy` via `UseSignInPolicy<T>(scheme)`|
|Disabled app user / refused|No session. OpenID Connect: 302 to `/sign-in-refused` (of the requested tenant). Persona: 403 `identity.sign-in-refused`|
|Roles|Role source at each sign-in; claims and an own source are copied onto the app user, stored roles are never written back; personas take the roles of `personas.json`|
|Session|BFF claims (`name`, `email`, tenant, `bff_sid`, `bff_scheme`) + `sub` = app user id + `permission` per role provider grant (Configuration + Code + own; unmapped roles grant nothing)|

Every sign-in scheme goes through the app users: an additional BFF sign-in scheme that does not (only OpenID Connect and `persona` do) stops the host at start, and a cookie sign-in past `AppUserSignIn` throws.

Resolvers match only verified claims (ADR-0036): an e-mail only with `email_verified = true`, a student number only from the issuer that owns it. An unverified claim lets anyone who can set it at their identity provider take over that app user.

Store (`IAppUserStore`): a login (provider + key) belongs to one app user, so the store keeps it unique (a unique index). `CreateAsync(user, login)` creates the app user with its first login in one step and returns `false` (nothing created) when the login is taken; the sign-in then re-reads the login, so concurrent first sign-ins end in one app user. `AddLoginAsync` returns `false` when the login is another app user's. `SetRolesAsync` replaces the roles only: a sign-in never undoes a change an admin makes at the same moment. `RefreshRolesAsync` (optional): the same during a session, which must not end it. `MarkRolesSyncedAsync` (optional): roles were just taken over from outside. The identity module stores them in ASP.NET Core Identity (ADR-0062); an own store: `UseAppUserStore<T>()`.

Tenant: sign-in and role refresh run in a scope of their own, in the tenant the session names (the store sees the scope's `ITenantContext`); an unknown tenant is refused (see the table) before anything is created; without a tenant claim: the host scope.

Member of a tenant: the identity provider's tenant claim, or, when the ID token names no tenant and the store has users per tenant (`IAppUserStore.HasUsersPerTenant`), a known login in the tenant the sign-in asks for (`/bff/login?tenant=<id>`, tenant path) or its named first admin (`IFirstTenantAdmin`, the identity module). Anyone else ends on `/bff/tenant-no-access`, also with the policy `Open`: the visitor chooses that tenant, not the provider.

`sub` = `ICurrentUser.UserId` = the shell's `useAuth().user.id`: filter "my" items on `ICurrentUser.UserId` in the handler (object-level authorization).

## A new login with the address of a user
Somebody signs in with an unknown login whose e-mail address is of a user of the same tenant. The app chooses per provider what happens; without a choice the host does not start: `i.WhenEmailIsKnown(scheme, linking)` or `KnownEmail:<scheme>`.

|`KnownEmailLinking`|What the person does|
|-|-|
|`Refuse`|Nothing is linked and no second user is made; `/sign-in-refused?reason=email-known` says to sign in the old way|
|`CodeByMail`|Types the code that is mailed to the known address|
|`OldSignIn`|Signs in once with the old login: both are proved. Strongest|
|`CodeByMail \| OldSignIn`|Both, the code first|
|`Automatic`|Nothing: the login is linked at once|

- **`Automatic`: who controls the address at that provider gets the account**, with all its roles. Only for a provider that you trust to give an address to one person, such as the own Entra ID tenant; never for a provider where people choose their address or an address is given out again. It is set per provider, never for all.
- Every way needs an address that is verified on both sides (`email_verified`, Entra ID: `xms_edov`) and one enabled user with it; else it counts as `Refuse`. So does a user with a [second step](Moderato.Modules.Identity.TwoFactor.md): the new login would go around it; the user adds it on the account page. The address of a user of another tenant says nothing.
- Everything but `Refuse` needs [`AddLoginLinks()`](Moderato.Modules.Identity.AccountMail.md#more-logins-per-user): the person gets a mail about every new login.
- A code works 10 minutes; at most 5 codes and 10 attempts per user and hour, also from another browser.
- An own store implements `FindByEmailAsync`; the default finds nobody.

`GET /bff/login/add?returnUrl=` adds a login to the signed-in user and comes back with `?login=added`, `own`, `in-use`, `refused`, `stopped` or `merged`. A login of another user is `in-use`, or with `AllowMerging()` the question to make one of the two.

## Who manages users and roles (ADR-0062)
|Mode|In code|What happens|
|-|-|-|
|The identity provider|`i.UseProviderManagedUsers(roleMap, claimType?, scheme?)`|Everyone the provider lets in gets a minimal stored app user (id, login, name) at the first sign-in; claims become static roles through `roleMap` at every sign-in; no management endpoints, unless `ManageUsers()` of the [identity module](Moderato.Modules.Identity.md#manage-users-only): see and block, roles read-only. A policy in `Schemes:<scheme>` or `UseSignInPolicy<T>` stays|
|The app|Default (`RoleSource:Kind = Database`)|Roles are kept in the store. Endpoints to manage them: `ManageRoles` of the [identity module](Moderato.Modules.Identity.md); screens: #442|

```csharp
builder.AddModeratoIdentity(i => i
    .UseProviderManagedUsers(new Dictionary<string, string[]> { ["bank-teller"] = ["teller"] })   // claim value → static roles
    .AddRole("teller", BankingPermissions.AccountsRead, BankingPermissions.AccountsOpen));        // static role → permissions
```
Everyone at the provider: restrict who gets a token there (Entra ID: "assignment required"), or set a sign-in policy.

## Role source and refresh
One role source per app; never two together.

|`RoleSource:Kind`|Roles from|
|-|-|
|`Database` (default)|`AppUser.Roles` in the store, managed in the app|
|`Claims`|`ClaimType` values of a sign-in through a scheme in `Schemes`, mapped by `RoleMap`, and the claims of `ClaimMappings`; other schemes and refreshes keep the roles copied at the last sign-in|
|Own (`UseRoleSource<T>()`)|Anything else; wins over `Kind`|

`GetRolesAsync(user, scheme, signIn, ct)`: `scheme` is set by the framework (never an identity provider claim); `signIn` is the scheme's principal at sign-in, `null` at a refresh.

Refresh through `CookieAuthenticationEvents.OnValidatePrincipal`: `Interval` (default, every `RoleRefreshInterval` = 15 min, re-issues the cookie each check) or `EveryRequest` (re-issues the cookie only when the claims changed). A changed role reaches the session then; a deleted or disabled app user loses the session. With the identity module a block, or other roles for the user, ends every session at once; `IUserAccessEnder`: called on a block, and after another password, for what lets a user in besides a session. When the BFF [asked the provider again](Moderato.AspNetCore.Bff.md#asked-again-at-the-provider), the claims of now (`RecheckedSignIn`) go through the role source at once; roles that change this way end no session.

### A role in code
```csharp
// Ticketing.Host/Roles/ViewerRole.cs (samples/Ticketing)
public sealed class ViewerRole : IStaticRole
{
    public static string Name => "viewer";                      // stored with its users: never changes

    public static RoleLevels Levels => RoleLevels.Tenant;       // where it can be given; None: roles are not managed in the app

    public static IEnumerable<string> Permissions => [CatalogPermissions.Read, ReservationsPermissions.OrdersPlace];
}
```
`AddRole<ViewerRole>()`; without a class (tests): `AddRole(role, levels, permissions)`; all of them: `IStaticRoles`.

|A role in|For|
|-|-|
|Code (`IStaticRole`)|Only what the app cannot do without: tenant admin, platform admin, the default role, a role that code names|
|Configuration (`RolePermissions`)|Permissions that differ per environment; adds to a code role with the same name|
|Database (own roles)|Everything else: admins make them, `AllowOwnRoles` of the [identity module](Moderato.Modules.Identity.md#manage-roles-in-the-app)|

Roles live in the host that signs users in (`<App>.Host/Roles/`), also when a module becomes its own service: only that host turns roles into permissions, the service gets permissions. It then ships its `<M>.Application.Contracts` (the permission constants) to that host. A module has no roles (ADR-0039).
`IRolePermissions.GetAsync(roles)` = the permissions over all role providers; a provider that answers `true` to `IsRoleDisabledAsync` switches the role off for all. A caller without a session: `IAppUserPermissions.GetAsync(user, scheme)` asks the role source again.

## Persona sign-in
`personas.json` in the content root (the fake OIDC provider reads the same file): `[{ "id", "name", "tenant", "tenantId", "roles": [], "email" }]` (`tenant` = the slug, shown; `tenantId` = the GUID, issued as claim; a tenant without its tenantId refuses to start). Optional `"hasSecondStep": true` ([sign-in requirements](Moderato.AspNetCore.Bff.SignInRequirements.md)); for the fake provider `"claims": { "amr": ["pwd", "mfa"] }`. `GET /bff/login?scheme=persona&persona=<id>&returnUrl=/x` signs in and redirects; unknown id 400 `identity.unknown-persona`. Allowed only in `Personas:Environments` (default `Development`, `Testing`) and never in Production, whatever the list says: elsewhere the host refuses to start (`OptionsValidationException`). The sign-in is a plain `GET`, so a link on another site can sign a test environment's browser in as a persona (login CSRF): acceptable for test environments only, one more reason it never runs in Production.

## Configure (`Moderato:Identity`)
|Setting|Default|Meaning|
|-|-|-|
|`Schemes:<scheme>:SignIn`|`InviteOnly` (`persona`: `Open`)|Sign-in policy of a first sign-in|
|`Schemes:<scheme>:DefaultRoles`|—|Roles of an app user `Open` creates|
|`KnownEmail:<scheme>`|none: required|What a known address does, such as `CodeByMail, OldSignIn`|
|`RoleSource:Kind` · `ClaimType` · `Schemes`|`Database` · `roles` · —|The role source; `Claims` needs `Schemes`|
|`RoleMap`|—|External role (value of `ClaimType`) → Moderato roles|
|`ClaimMappings`|—|`ClaimType` + `Value` → `Role`, for claims of other types, such as Entra ID groups; an incomplete one stops the start|
|`RolePermissions`|—|Configuration role provider: role → permissions|
|`RoleRefresh` · `RoleRefreshInterval`|`Interval` · 15 min|Role refresh|
|`Personas:Environments` · `Personas:File`|`Development`, `Testing` · `personas.json`|Persona sign-in (Production never)|

## Rules
- [Security](../../../../moderato-engineering/skills/security/SKILL.md) · ADR-0036 · ADR-0062 · ADR-0039 · ADR-0026
- Modules key on the app user id (`ICurrentUser.UserId`), never on the store.
