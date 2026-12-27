# Roles per unit and lists over units

Who may see and do what on which unit (ADR-0061). The units themselves: [units.md](units.md).

## Roles per unit
With `ManageRoles` of the [identity module](../../packages/references/Moderato.Modules.Identity.md) a user has roles on the tenant and on units. A role on a unit also counts for every unit below it; `RoleLevels.ThisLevelOnly` opts out. The module that stores the units registers them once: `services.AddUnitTree<BankingDbContext>(units => units.ReserveOldSlugs())` ([old slugs](units-lifecycle.md#create-rename-archive-restore)).

|Question|Ask|
|-|-|
|Which units have this permission?|`await access.GetAsync(BankingPermissions.BoxesRead, ct)` → `VisibleUnits` (`IUnitAccess`)|
|May the user do this in unit X?|`visible.Contains(x)` in the handler; no → the error of the use case. The endpoint: `RequireAuthorization()`|
|May the user do this in the unit of the request?|`RequireAuthorization(permission)` on the endpoint: asked on the unit in the path, outside a unit on the tenant|
|May the user create a unit below X?|The same, asked for X: one permission per unit type (`banking.branches.create`). A unit on the highest level: `RequireAuthorization(permission)`|
|Which units show in a list?|`db.Set<Branch>().WhereVisible(visible)`: the app chooses the permission, e.g. at least read|

Without managed roles a permission of the signed-in user, or of a system actor, counts for every unit.

## Lists over several units
The handler asks the access, the read store widens its own rows with it:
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
<!-- snippet: across-units -->
```csharp
// Banking.Infrastructure.Database/SafeDepositBoxes/BoxesInRegionReadStore.cs — The scope is in a region: its boxes, of the branches the user may see. The tenant filter stays.
public Task<PagedResult<BoxListItem>> ListAsync(
    VisibleUnits visible,
    PageRequest page,
    CancellationToken cancellationToken) =>
    db.Set<SafeDepositBox>()
        .AcrossUnits(visible.Below<Region>())
        .OrderBy(box => box.Number).ThenBy(box => box.Id)
        .ToPagedResultAsync(
            page,
            box => new BoxListItem
            {
                Id = box.Id,
                Number = box.Number,
                BranchId = EF.Property<UnitId>(box, UnitOwnership.KeyOf<Branch>()),
            },
            cancellationToken);
```
- `AcrossUnits(visible.Below<Region>())`: the scope is in a region. `AcrossUnits(visible)`: the whole tenant, in a scope without a unit.
- Whole tenant or whole region visible → no unit list in the SQL; otherwise `IN` lists on the stored keys, never a subquery on roles per row.
- Region not stored on the row → its branches, up to 1,000; more is an error: store the higher unit ([table](units.md#store-higher-units-too)).
- Read-only: untracked, no `ExecuteUpdate`/`ExecuteDelete`. The rows of the list appear once in the query; other unit-owned entities keep the filter of the scope.
- `VisibleUnits` comes from `IUnitAccess`, never from `VisibleUnits.Everywhere`/`Of` in application or infrastructure code (`QueriesKeepTheIsolationFilters`). Tests make their own.
- Index for the sort: `(TenantId, <key>, <sort column>)`.
