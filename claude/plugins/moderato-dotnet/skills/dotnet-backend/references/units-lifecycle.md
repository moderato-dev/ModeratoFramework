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
A unit is an aggregate ([units.md](units.md)): the handler asks the permission and whether the slug is taken, the unit decides, `IUnitRepository<TUnit>` only loads and saves. Creating asks the permission on the parent, the rest on the unit itself; no permission = `UnitNotFoundError`. Audit it like any aggregate: `audit.Entity<Branch>("branch", branch => branch.Id)`; without it the scope records nothing.
<!-- snippet: unit-type create-unit -->
```csharp
// Banking.Domain.Shared/Branches/Branch.cs
public sealed class Branch : Unit<Region>
{
    private Branch(UnitId id, UnitId parentId, UnitSlug slug, string name)
        : base(id, parentId, slug, name)
    {
    }

    public static Result<Branch, CreateBranchRuleError> Create(
        Region region,
        UnitSlug slug,
        string name,
        TimeProvider time)
    {
        if (region.IsArchived)
            return new UnitArchivedError(region.Id);

        if (!IsValidName(name))
            return new InvalidUnitNameError();

        return new Branch(UnitId.New(time), region.Id, slug, name.Trim());
    }
}

// Banking.Application/Branches/CreateBranchHandler.cs
public sealed record CreateBranchCommand(UnitId RegionId, CreateBranchRequest Request);

public sealed class CreateBranchHandler(
    IUnitAccess access,
    IUnitRepository<Region> regions,
    IUnitRepository<Branch> branches,
    TimeProvider time,
    IAuditScopeFactory audits
) : ICommandHandler<CreateBranchCommand, Result<CreateBranchResponse, CreateUnitError>>
{
    public async Task<Result<CreateBranchResponse, CreateUnitError>> HandleAsync(
        CreateBranchCommand command,
        CancellationToken cancellationToken)
    {
        // The repository checks no permission: the use case does, on the parent.
        var visible = await access.GetAsync(BankingPermissions.BranchesCreate, cancellationToken);
        if (!visible.Contains(command.RegionId)
            || await regions.GetAsync(command.RegionId, cancellationToken) is not { } region)
            return new UnitNotFoundError(command.RegionId);

        if (await branches.SlugExistsBelowAsync(command.RegionId, command.Request.Slug, cancellationToken))
            return new UnitSlugTakenError(command.Request.Slug);

        var branch = Branch.Create(region, command.Request.Slug, command.Request.Name, time);
        if (branch.IsFailure)
            return branch.Failure;

        using var audit = audits.Begin("audit.branches.created", ("branchName", branch.Value.Name));

        var added = await branches.AddAsync(branch.Value, cancellationToken);
        if (added.IsFailure)
            return added.Failure;

        return new CreateBranchResponse { BranchId = branch.Value.Id };
    }
}
```
|Action|In the handler|Refused|
|-|-|-|
|Create|`SlugExistsAsync(slug)`, below a parent `SlugExistsBelowAsync(parentId, slug)` → `<Unit>.Create(...)` → `AddAsync`|Slug taken within the parent: `UnitSlugTakenError` (409, on the `Slug` field). Below an archived unit: `UnitArchivedError` (409). Name: `InvalidUnitNameError` (400)|
|Rename: slug, name or both|`GetAsync` → `SlugExistsBesideAsync(unit, slug)` → `unit.Rename(slug, name)` → `SaveAsync`|The same. An app that does not allow it offers no such use case|
|Archive|`GetAsync` → `unit.Archive(time)` → `SaveAsync`|While a higher unit is archived. The unit and every unit below it: read-only, hidden in lists and breadcrumb. Its pages still open, to read|
|Restore|`GetAsync` → `unit.Restore()` → `SaveAsync`|While a higher unit is archived. Brings back what was archived with it; a unit below it that was archived on its own stays archived|

- Two requests at the same moment: the unique index decides; `AddAsync` and `SaveAsync` return its `UnitSlugTakenError`. `SaveAsync` also returns `ConcurrencyConflictError`.
- The old slug after a rename is the app's choice, without it a slug cannot change: `AddUnitTree<TDbContext>(units => units.ReserveOldSlugs())` keeps redirecting, `FreeOldSlugsAfter(period)` for a while, `FreeOldSlugsAtOnce()` never.
- A write in an archived unit is refused when it is saved, also by a job, a message handler, `ExecuteUpdate` and `ExecuteDelete`: `UnitArchivedException`, in a request 409 `units.archived`. Raw SQL is not checked.
- The screen that restores units: `WhereVisible(visible, hasArchived: true)`.
- Moving and deleting a unit: not in the framework ([moving](units.md#store-higher-units-too)).

## Web app
`UnitBreadcrumb` in the header of the layout: [shell.md](../../../../moderato-react/skills/react-frontend/references/shell.md). Its lists hold the unit types of `ListWith<TUnit>(permission)`, only the units where the user has that permission.
