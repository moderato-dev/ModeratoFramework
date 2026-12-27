# Moderato.Units

The unit of the current scope: one unit with every unit above it. Works with and without tenants.

## Install
1. `<ModeratoUnits>true</ModeratoUnits>` (next to `Moderato.Layer.Host`), or `<PackageReference Include="Moderato.Units" />`
2. Web host: `builder.AddModeratoUnits(units => ...)` ([Moderato.Units.AspNetCore](Moderato.Units.AspNetCore.md)); a worker: `builder.Services.AddModeratoUnits()`.

## Use
```csharp
// the edge that knows the unit, once per scope
accessor.Set(UnitPath.Of<Workspace>(workspaceId).Then<Project>(projectId));   // UnitContextAccessor

unitContext.Path?.Find<Workspace>();   // UnitId?; null = the scope is in no workspace
```

|Case|Result|
|-|-|
|`UnitPath.Of<Project>(id)`, a type with a parent|`ArgumentException`: start at the highest level|
|`.Then<T>(id)` with a type that is not directly below|Does not compile|
|Another path in a scope that has one|`InvalidOperationException`: create a scope per unit|
|`UnitTypes.ParentOf(type)` · `UnitTypes.Above(type)`|The declared levels, nearest first|
|Job, message or `Moderato.Http` call from a scope with a unit|Carries the id of that unit only (`unit-id`); the units above it are looked up in `IUnitTree` on arrival, so a moved unit works below its new parent. A unit that no longer exists: `InvalidOperationException`|
|`UnitPath.Find(tree, id)`|The path of a stored unit; `null` when it does not exist|

## Rules
- [Units](../../dotnet-backend/references/units.md)
- Domain and application code never use `IUnitContext`; the database filter does ([Moderato.Units.EntityFrameworkCore](Moderato.Units.EntityFrameworkCore.md)).
