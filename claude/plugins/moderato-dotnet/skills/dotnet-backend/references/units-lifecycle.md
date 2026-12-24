# Create, rename and archive units; the unit in the path

The units of an app and their data: [units.md](units.md). Decision: ADR-0065.

## The unit of a request
The host says how a request names its unit, no default: without a choice the app does not start. `UseModerato()` does the rest.
<!-- snippet: host-units -->
```csharp
// Banking.Host/Program.cs
builder.AddModeratoUnits(units => units
    .UsePath<Branch>("/r/{region}/b/{branch}")               // behind the tenant path: /t/acme/r/flanders/b/ghent
    .ListWith<Region>(BankingPermissions.BoxesRead)           // the lists of the breadcrumb: who sees which units
    .ListWith<Branch>(BankingPermissions.BoxesRead));
```
|Choice|For|
|-|-|
|`UsePath<Branch>("/r/{region}/b/{branch}")`|The suggested way: readable, can be bookmarked. The format is free: every level once, highest first, each after a fixed segment. Several calls: one per lowest unit type|
|`UseResolver<T>()`|What the app reads itself (`IUnitResolver`, returns the `UnitId`): a header, a query value|

- `/t/acme/r/flanders/b/ghent/accounts`: endpoints and pages see `/accounts` and never name the unit. A path may stop at a higher level: `/r/flanders/settings`.
- A permission of an endpoint (`RequireAuthorization(permission)`) is asked on the unit of the request; outside a unit, on the tenant.
- `RequireUnit<Branch>()` on endpoints that work on the data of a branch: 404 outside one, instead of an error at the first query.
- Links from outside the unit (mail, job): store the `UnitId`, make the link with `UnitLinks.PathOfAsync` when it is shown.
- Jobs and messages carry the id of the unit; the units above it are looked up when the work starts.

## Create, rename, archive, restore
`IUnits` does the work and saves at once; it checks no permission, the use case does. Creating asks the permission on the parent, the rest on the unit itself; no permission = `UnitNotFoundError`.
<!-- snippet: create-unit -->
```csharp
// Banking.Application/Branches/CreateBranchHandler.cs
public sealed class CreateBranchHandler(
    IUnitAccess access,
    IUnits units,
    TimeProvider time
)
{
    public async Task<Result<CreateBranchResponse, CreateUnitError>> HandleAsync(
        UnitId regionId,
        CreateBranchRequest request,
        CancellationToken cancellationToken)
    {
        // IUnits checks no permission: the use case does, on the parent.
        var visible = await access.GetAsync(BankingPermissions.BranchesCreate, cancellationToken);
        if (!visible.Contains(regionId))
            return (CreateUnitError)new UnitNotFoundError(regionId);

        var branch = request.ToBranch(UnitId.New(time), regionId);
        var created = await units.CreateAsync(branch, cancellationToken);
        if (created.IsFailure)
            return created.Error;

        return new CreateBranchResponse { BranchId = branch.Id };
    }
}
```
|Action|Result|
|-|-|
|`CreateAsync(unit, ct)`|The slug is unique within the parent; taken: `UnitSlugTakenError` (409). Below an archived unit: `UnitArchivedError` (409)|
|`RenameAsync(id, slug, name, ct)`|Slug, name or both. An app that does not allow it offers no such use case|
|`ArchiveAsync(id, ct)`|The unit and every unit below it: read-only, hidden in lists and breadcrumb. Its pages still open, to read|
|`RestoreAsync(id, ct)`|Brings back what was archived with it; a unit below it that was archived on its own stays archived. Refused while a higher unit is archived|

- The old slug after a rename is the app's choice, without it a slug cannot change: `AddUnitTree<TDbContext>(units => units.ReserveOldSlugs())` keeps redirecting, `FreeOldSlugsAfter(period)` for a while, `FreeOldSlugsAtOnce()` never.
- A write in an archived unit is refused when it is saved, also by a job, a message handler, `ExecuteUpdate` and `ExecuteDelete`: `UnitArchivedException`, in a request 409 `units.archived`. Raw SQL is not checked.
- The screen that restores units: `WhereVisible(visible, hasArchived: true)`.
- Moving and deleting a unit: not in `IUnits` ([moving](units.md#store-higher-units-too)).

## Web app
`UnitBreadcrumb` in the header of the layout: [shell.md](../../../../moderato-react/skills/react-frontend/references/shell.md). Its lists hold the unit types of `ListWith<TUnit>(permission)`, only the units where the user has that permission.
