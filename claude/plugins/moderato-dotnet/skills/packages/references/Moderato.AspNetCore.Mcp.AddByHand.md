# Moderato.AspNetCore.Mcp: add it to an app by hand

Part of [Moderato.AspNetCore.Mcp](Moderato.AspNetCore.Mcp.md). For an app that was generated without `--mcp`, and for one organisation: `moderato new` refuses `--mcp` with `--single-tenant`, because it generates the users of the app only with `--user-scope per-tenant`.

An example of every step: generate an app next to yours with `--mcp --user-scope per-tenant --auth fake` and compare.

## 1. The app keeps its users
An AI client works as a user of the app. Skip this step when `Setup/SignIn.cs` has `AddModeratoIdentity`. Needs the cookie BFF with `oidc` or the fake provider; not with local accounts (#165).
```csharp
builder.AddIdentityModule(identity => identity                              // after AddModeratoBff()
    .UseSqlServerConnectionString("Identity", fallbackName: "Default"));    // with tenants also .UseUsersPerTenant()
builder.AddModeratoIdentity(i => i
    .WhenEmailIsKnown(BffDefaults.OpenIdConnectScheme, KnownEmailLinking.Refuse));
```
```json
"Moderato": { "Identity": {
  "Schemes": { "Moderato.Bff.OpenIdConnect": { "SignIn": "Open" } },
  "RoleSource": { "Kind": "Claims", "Schemes": [ "Moderato.Bff.OpenIdConnect" ], "ClaimType": "roles" },
  "RoleMap": { "admin": [ "admin" ], "viewer": [ "viewer" ] } } }
```
- Packages: `Moderato.AspNetCore.Identity` and `Moderato.Modules.Identity` in the host, `Moderato.Modules.Identity.Migrations` in the Migrator, with `.AddIdentity(hasUsersPerTenant: false)` (`true` with tenants).
- This keeps the roles of the identity provider. Every provider role needs a `RoleMap` entry (provider role → roles of the app), also when the names are equal: an unmapped value grants nothing, in the app and over MCP.
- Move `Moderato:Bff:RolePermissions` to `Moderato:Identity:RolePermissions`, in every `appsettings*.json`. The convention test `UsingTheFakeIdentityProvider` reads them there too: change `HostRoles`. Roles given in the app instead: [identity module](Moderato.Modules.Identity.md#manage-roles-in-the-app).
- Add `identity` to the `AuditedModules(...)` of the audit module.

## 2. The app is its own authorization server
[Moderato.Modules.AuthorizationServer](Moderato.Modules.AuthorizationServer.md#install), all steps: host, Migrator (`.AddAuthorizationServer()`), and `connectSteps` on the sign-in pages. Choose the permission groups (`PermissionEffect`: `using Moderato.AspNetCore.Endpoints;`), which AI products may connect, how long consent and tokens last. Production needs certificates.

## 3. The endpoint and the tools
1. [Install](Moderato.AspNetCore.Mcp.md#install): `AddModeratoMcp()`, and `app.MapModeratoMcp("/mcp", mcp => mcp.AddModules())` after `UseModerato()`.
2. Tools per module: [Use](Moderato.AspNetCore.Mcp.md#use). Each permission of a tool goes in a permission group: without a group a call has no permissions.
3. The committed tool list and its budget: [Moderato.Testing.Integration.Mcp](Moderato.Testing.Integration.Mcp.md#the-list-of-tools).

## Check
Run the Migrator, start the host, then `claude mcp add --transport http <app> https://<host>/mcp` and `claude mcp login <app>`: the sign-in page asks for consent.

## Rules
- ADR-0067 · ADR-0066 · ADR-0063 · ADR-0062
