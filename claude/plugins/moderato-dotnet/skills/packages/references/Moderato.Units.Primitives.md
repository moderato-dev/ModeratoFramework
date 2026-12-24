# Moderato.Units.Primitives

For contracts of apps with units: the base the app's unit types inherit, and `UnitId` (level 0, ADR-0042, ADR-0065). Apps without units never reference it.

## Install
1. `<ModeratoUnits>true</ModeratoUnits>` in the app's `Directory.Build.props`: `Moderato.Sdk` adds it next to `Moderato.Layer.Domain.Shared`, `.Domain` and `.Contracts` ([Moderato.Sdk](Moderato.Sdk.md)). Or `<PackageReference Include="Moderato.Units.Primitives" />`.
2. No registration: `AddModeratoUnits` ([Moderato.Units](Moderato.Units.md)) adds `UnitsStronglyTypedValues.Catalog`.

## Use
```csharp
public sealed class Workspace : Unit;              // highest level
public sealed class Project : Unit<Workspace>;     // below a workspace

var project = new Project { Id = UnitId.New(timeProvider), ParentId = workspace.Id, Slug = slug, Name = "Studio" };
```

|Type|Meaning|
|-|-|
|`UnitId`|`[StronglyTypedId(GuidKind.V7)]`: unique over all unit types, never changes; rows, links and messages hold it, never the name|
|`UnitSlug`|The readable name in the URL, unique within the parent: lowercase letters, digits, inner hyphens, at most 63. `UnitSlug.Create(text)` → 400 `InvalidUnitSlugError`|
|`Unit`|Base of every unit type: `Id`, `Slug`, `Name`, `ArchivedAt`|
|`Unit<TParent>`|A unit type below another: also `ParentId`|

## Rules
- [Units](../../dotnet-backend/references/units.md)
