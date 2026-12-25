# Moderato.AspNetCore.Units

The unit of a request: from the path or the app's own resolver, looked up in the tenant; and the endpoints behind the breadcrumb of the shell (ADR-0065).

## Install
1. `<ModeratoUnits>true</ModeratoUnits>` (next to `Moderato.Layer.Api` and `.Host`), or `<PackageReference Include="Moderato.AspNetCore.Units" />`
2. Host: the call below; `app.UseModerato()` ([Moderato.Hosting](Moderato.Hosting.md)) puts the middlewares in place. A module fixture: `services.AddModeratoUnitResolution(units => ...)`.
3. The module that stores the units: `services.AddUnitTree<TDbContext>(units => ...)` ([Moderato.EntityFrameworkCore.Units](Moderato.EntityFrameworkCore.Units.md)).

## Use
<!-- snippet: host-units -->
```csharp
// Banking.Host/Program.cs
builder.AddModeratoUnits(units => units
    .UsePath<Branch>("/r/{region}/b/{branch}")               // behind the tenant path: /t/acme/r/flanders/b/ghent
    .ListWith<Region>(BankingPermissions.BoxesRead)           // the lists of the breadcrumb: who sees which units
    .ListWith<Branch>(BankingPermissions.BoxesRead));
```
|Type|What|
|-|-|
|`UsePath<TUnit>(format)`|Every level once, highest first, each after a fixed segment; the placeholder is the unit type in camelCase. The host puts the formats in `/config.json` (`unitPaths`)|
|`UseResolver<T>()`|An `IUnitResolver` of the app: returns the `UnitId`, or `null` when the request names none|
|`ListWith<TUnit>(permission)`|The breadcrumb lists the units of this type where the user has the permission. A type without it: no list, and no breadcrumb on its pages|
|`RequireUnit<TUnit>()`|On an endpoint or group: only in such a unit|
|`UnitLinks.PathOfAsync(unitId, "/items", ct)`|`/w/core/p/studio/items`, without the tenant (`TenantLinks`)|

## Behaviour
|Case|Result|
|-|-|
|Path with units|Moves to `Request.PathBase`: endpoints, routes and generated links stay as they are|
|Unknown unit, or below another parent|404 `units.unknown`|
|Not signed in|401 first: nobody finds out which units exist|
|Former slug that still redirects|307 to the same path with the current slug|
|Path and resolver name different units|400 `units.conflict`|
|`RequireUnit<T>()` outside a `T`|404 `units.required`|
|Permission of the endpoint|Asked on the unit of the request (`IUnitAccess`); outside a unit on the tenant|
|Write in an archived unit|409 `units.archived`|
|No `UsePath` and no `UseResolver`, or no `AddUnitTree`|The app does not start|
|Audit log|Names the unit of the request (`WorkOrigin.UnitId`)|

Breadcrumb endpoints (`MapModeratoUnitBreadcrumb`, by `UseModerato()`): `GET /api/moderato/units/current` and `/options?unitType=&search=`, at most 20 units, archived ones left out.

By hand: `UseModeratoUnitAddress()` after the tenant address, `UseModeratoUnitResolution()` after the tenant resolution and before `UseAuthorization()`.
A credential limited to units (a personal key) is an authentication handler that sets `CredentialUnitsFeature` on the request: the request must name one of those units or one below it, else 403 `units.credential-not-allowed` (also when it names none). Without the feature nothing is limited.

## Rules
- [Create, rename, archive; the unit in the path](../../dotnet-backend/references/units-lifecycle.md) · [Units](../../dotnet-backend/references/units.md)
