# Moderato.Units.Abstractions

For handlers: create, rename, archive and restore units (ADR-0065), and where the current user has a permission: the filter of a list over units and the check on one unit (ADR-0061).

## Install
1. `<ModeratoUnits>true</ModeratoUnits>` (next to `Moderato.Layer.Application`), or `<PackageReference Include="Moderato.Units.Abstractions" />`
2. Host: `builder.AddModeratoUnits(units => ...)` ([Moderato.Units.AspNetCore](Moderato.Units.AspNetCore.md)). The module that stores the units: `services.AddUnitTree<TDbContext>(units => ...)` ([Moderato.Units.EntityFrameworkCore](Moderato.Units.EntityFrameworkCore.md)).

## Use
<!-- snippet: units-visible -->
```csharp
// Banking.Application/SafeDepositBoxes/BoxesInRegionHandler.cs
public sealed record BoxesInRegionQuery(PageRequest Page) : IQuery<PagedResult<BoxListItem>>;

public sealed class BoxesInRegionHandler(
    IUnitAccess access,
    IBoxesInRegionReadStore store
) : IQueryHandler<BoxesInRegionQuery, PagedResult<BoxListItem>>
{
    public async Task<PagedResult<BoxListItem>> HandleAsync(
        BoxesInRegionQuery query,
        CancellationToken cancellationToken)
    {
        // The branches where a role gives this permission: on the branch, on its region, or for the whole tenant.
        var visible = await access.GetAsync(BankingPermissions.BoxesRead, cancellationToken);
        return await store.ListAsync(visible, query.Page, cancellationToken);
    }
}
```

|Type|What|
|-|-|
|`IUnitAccess.GetAsync(permission, ct)`|`VisibleUnits` of the current user; an own one leaves out what `Principal.IsWithinPermissionLimit(permission)` refuses|
|`VisibleUnits`|`Contains(unit)`, `ContainsWithBelow(unit)`, `IsEverywhere`, `IsNone`, `Below<TUnit>()`. A unit that does not exist in the tenant is never visible|
|`IUnitRepository<TUnit>`|Loads and saves, decides nothing, checks no permission: `GetAsync` (archived ones too), `SlugExistsAsync(slug)` (highest level), `SlugExistsBelowAsync(parentId, slug)`, `SlugExistsBesideAsync(unit, slug)` (before a rename), `AddAsync`, `SaveAsync`|
|`CreateUnitError` · `RenameUnitError` · `ChangeUnitStatusError`|The errors of the use cases: rule errors of the unit, `UnitNotFoundError`, `UnitSlugTakenError`, `ConcurrencyConflictError`|
|`UnitArchivedException`|A write in an archived unit; in a request 409 `units.archived`|
|`IUnitTree.GetAsync(ct)` · `GetNow()`|`UnitTree`: `Find`, `FindBySlug`, `WithAbove`, `Below`, `IsAtOrBelow`, `IsArchived`; empty in the host scope of an app with tenants|
|`VisibleUnits.Everywhere(tree)` · `VisibleUnits.Of(tree, withBelow, thisLevelOnly)`|For an own `IUnitAccess` and tests; application and infrastructure code never call them (`QueriesKeepTheIsolationFilters`)|

- Who implements `IUnitAccess`: by default (`AddPermissions`) a permission counts for every unit: the claim `PermissionOptions.ClaimType` of the signed-in user, and a system actor (job, message handler) as in `HasPermission`; the identity module with `ManageRoles` uses the roles per unit; an app with its own roles registers its own (`AddScoped`, in the host after the modules).

## Rules
- [Roles per unit and lists over units](../../dotnet-backend/references/units-access.md) · [Create, rename, archive](../../dotnet-backend/references/units-lifecycle.md)
