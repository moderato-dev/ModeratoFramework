# Moderato.Units

The unit of the current scope: one unit with every unit above it. Works with and without tenants.

## Install
1. `<ModeratoUnits>true</ModeratoUnits>` (next to `Moderato.Layer.Host`), or `<PackageReference Include="Moderato.Units" />`
2. Host: `builder.Services.AddModeratoUnits();`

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

- `AddModeratoUnits()` also registers `IUnitAccess` ([Moderato.Units.Abstractions](Moderato.Units.Abstractions.md)): a permission of the signed-in user counts for every unit. The identity module with `ManageRoles` replaces it with the roles per unit.
- Nothing sets the unit from a request yet, and jobs and messages do not carry it: the app sets it.

## Rules
- [Units](../../dotnet-backend/references/units.md)
- Domain and application code never use `IUnitContext`; the database filter does ([Moderato.EntityFrameworkCore.Units](Moderato.EntityFrameworkCore.Units.md)).
