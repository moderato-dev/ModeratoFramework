# Moderato.Modules.Identity.Contracts

The integration events of the [identity module](Moderato.Modules.Identity.md) (ADR-0036, ADR-0062), for modules that react to a change of an app user. BCL-only.

## Install
1. `<PackageReference Include="Moderato.Modules.Identity.Contracts" />` in the subscribing module's project; arrives in the host with `Moderato.Modules.Identity`.
2. Nothing to register: types only. References `Moderato.Contracts`.

## Use
```csharp
services.AddMessaging(LessonsNames.Module, m => m
    .On<AppUserCreatedIntegrationEvent>().HandleWith<CreateStudent>());
```

|Event|Wire name|Payload|
|-|-|-|
|`AppUserCreatedIntegrationEvent`|`identity.app-user-created.v1`|`AppUserId`|
|`LoginAddedIntegrationEvent` · `LoginRemovedIntegrationEvent`|`identity.login-added.v1` · `identity.login-removed.v1`|`AppUserId`, `LoginProvider` (scheme and issuer, never the key)|
|`AppUserRolesChangedIntegrationEvent`|`identity.app-user-roles-changed.v1`|`AppUserId`, `Roles` (all roles after the change, sorted)|
|`AppUsersMergedIntegrationEvent`|`identity.app-users-merged.v1`|`SurvivingAppUserId`, `MergedAppUserId`; not published yet (#231)|

## Rules
- `AppUserId` = `ICurrentUser.UserId`; key your own domain object on it. No name or e-mail in an event.
- Tenant: the `tenant-id` header; the handler runs in that tenant.
- Handlers are idempotent: a message can arrive twice ([reliability.md](../../dotnet-backend/references/reliability.md)). On `AppUsersMerged` re-point references from the merged to the surviving user.
