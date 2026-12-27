# Moderato.Units.Primitives

For contracts of apps with units: the base the app's unit types inherit, and `UnitId` (level 0, ADR-0042, ADR-0065). Apps without units never reference it.

## Install
1. `<ModeratoUnits>true</ModeratoUnits>` in the app's `Directory.Build.props`: `Moderato.Sdk` adds it next to `Moderato.Layer.Domain.Shared`, `.Domain` and `.Contracts` ([Moderato.Sdk](Moderato.Sdk.md)). Or `<PackageReference Include="Moderato.Units.Primitives" />`.
2. No registration: `AddModeratoUnits` ([Moderato.Units](Moderato.Units.md)) adds `UnitsStronglyTypedValues.Catalog`.

## Use
A unit type is an aggregate: private constructor, a static `Create` that checks the name (`IsValidName`), in `<M>.Domain.Shared` ([example](../../dotnet-backend/references/units-lifecycle.md#create-rename-archive-restore)).
```csharp
public sealed class Workspace : Unit { … }              // highest level: base(id, slug, name)
public sealed class Project : Unit<Workspace> { … }     // below a workspace: base(id, parentId, slug, name)

var project = Project.Create(workspace, slug, "Studio", timeProvider);
var renamed = project.Value.Rename(slug, "Studio 2");   // then IUnitRepository<Project>.SaveAsync
```

|Type|Meaning|
|-|-|
|`UnitId`|`[StronglyTypedId(GuidKind.V7)]`: unique over all unit types, never changes; rows, links and messages hold it, never the name|
|`UnitSlug`|The readable name in the URL, unique within the parent: lowercase letters, digits, inner hyphens, at most 63. `UnitSlug.Create(text)` → 400 `InvalidUnitSlugError`|
|`Unit`|Base of every unit type: `Id`, `Slug`, `Name`, `ArchivedAt`, `IsArchived` (itself or with a unit above it); `Rename`, `Archive`, `Restore` return `InvalidUnitNameError` or `UnitArchivedError`|
|`Unit<TParent>`|A unit type below another: also `ParentId`|

## Rules
- [Units](../../dotnet-backend/references/units.md)
