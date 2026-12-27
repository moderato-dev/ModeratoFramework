# Moderato.Modules.Identity.Contracts

The integration events, permissions and API types of the [identity module](Moderato.Modules.Identity.md) (ADR-0036, ADR-0062), for modules that react to a change of an app user. No ASP.NET Core.

## Install
1. `<PackageReference Include="Moderato.Modules.Identity.Contracts" />` in the subscribing module's project; arrives in the host with `Moderato.Modules.Identity`.
2. Nothing to register: types only. References `Moderato.Contracts`, `Moderato.Results` and `Moderato.Units.Abstractions`.

## Use
```csharp
using Moderato.Modules.Identity.Contracts.Events;

services.AddMessaging(LessonsNames.Module, m => m
    .On<AppUserCreatedIntegrationEvent>().HandleWith<CreateStudent>());
```

|Event|Wire name|Payload|
|-|-|-|
|`AppUserCreatedIntegrationEvent`|`identity.app-user-created.v1`|`AppUserId`|
|`LoginAddedIntegrationEvent` · `LoginRemovedIntegrationEvent`|`identity.login-added.v1` · `identity.login-removed.v1`|`AppUserId`, `LoginProvider` (scheme and issuer, never the key)|
|`AppUserRolesChangedIntegrationEvent`|`identity.app-user-roles-changed.v1`|`AppUserId`, `Roles` (all roles for the whole tenant or app after the change, sorted; an own role by its id)|
|`AppUsersMergedIntegrationEvent`|`identity.app-users-merged.v1`|`SurvivingAppUserId`, `MergedAppUserId`; once per merge (`AllowMerging()`). No `LoginAdded` or `LoginRemoved` for the logins that move|

|Type|What|
|-|-|
|`IdentityPermissions`|One permission per action on users, sessions, roles and assignments (`identity.users.…`, `identity.sessions.…`, `identity.roles.…`, `identity.role-assignments.…`)|
|`IAccessResolver` → `UserAccess`|The current user's permissions: `Has(p)` whole tenant, `Has(p, unitId)` with roles on higher units, `HasOnAnyLevel(p)`, `UnitsWith(p)` → `VisibleUnits`; needs `ManageRoles`. A system actor has every declared permission|
|`ITenantAdmins`|`AddAsync(appUserId)` · `NameFirstAsync(email)`: the first admin of a tenant, for a sign-up of the app; checks no permission|
|`ITenantUsers`|The users of the tenant of the scope for the platform (the tenant module uses it): `SearchAsync`, `DisableAsync`, `EnableAsync`; needs `UseUsersPerTenant()`; checks no permission|
|`….Requests`, `….Responses`, `….Queries` and the errors of the role and user endpoints|[Moderato.Modules.Identity](Moderato.Modules.Identity.md)|

## Rules
- `AppUserId` = `ICurrentUser.UserId`; key your own domain object on it. No name or e-mail in an event.
- Tenant: the `tenant-id` header; the handler runs in that tenant.
- Handlers are idempotent: a message can arrive twice ([reliability.md](../../dotnet-backend/references/reliability.md)). On `AppUsersMerged` re-point references from the merged to the surviving user.
