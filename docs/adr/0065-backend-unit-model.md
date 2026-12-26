# ADR-0065: Unit model: the app names its unit types, each entity declares its level

Accepted · backend · 2026-12-23

## Context
- A unit is a part of an organisation with its own data, members and roles, below the tenant or in an app without tenants (#295). Apps differ: one app has workspace → project, a music school only locations, a small app nothing.
- One forgotten filter shows the data of one unit in another.
- The framework only knows *units*. Names such as Workspace and Project belong to the app; the examples below use those two.

## Decision
**Unit types**
- The app declares its unit types in code by inheriting the unit base, with the parent type; the framework generates the helpers.
```csharp
public sealed class Workspace : Unit;
public sealed class Project : Unit<Workspace>;      // parent type

builder.Entity<Item>().IsOwnedBy<Project>();         // the level of this entity
builder.Entity<RoutingRule>().IsOwnedBy<Workspace>();
```
- Each entity declares the unit type it belongs to; key columns, indexes and filter follow. Rows that belong to no unit say so (`IsSharedAcrossUnits()`): `IsTenantOwned()` alone would hide a forgotten unit. A convention test fails on an entity without a declaration.
- Works with and without tenants: without, only the tenant column is missing.

**Keys**
- A row stores the tenant and its own unit. Higher units are optional, chosen by the app per entity (choice table in ADR-0061).
- A unit has a GUID that never changes and a readable name for the URL, unique within its parent, like a tenant (ADR-0064). Links, messages and references store the id, never the name.
- The app decides whether a unit can be renamed, and what happens to the old name (the policies of ADR-0064).
- Higher units are stored without gaps, from the parent up to the one the app chooses: only then can the database check each step.
- An entity that stores higher units gets a foreign key over own and higher unit together: the database refuses a combination that does not exist.

**Filter**
- Reads and writes stay inside the unit of the request; the filter cannot be switched off. No unit where one is needed = an error, not all data.
- A list over the units below a higher unit is one explicit call, always together with the filter on what the user may see (ADR-0061); a convention test fails without it. The tenant filter always stays.

**Moving a unit to another parent**
- The rules belong to the client app: the framework does not forbid it, and nothing in the design may rely on "never".
- No ready-made move for now. What it costs depends on the app's choice:

|The entity stores|Moving|List over a higher unit|
|-|-|-|
|Own unit only|One row changes: the unit|Up to 1,000 units (ADR-0061)|
|Higher units too|Every record below it must be updated|Fast at any size|

- An app that expects to move units stores the own unit only.
- A move also changes who may see everything below the unit: rights and cached units must follow.

## Rejected
|Alternative|Why|
|-|-|
|Always store all higher units|Makes moving expensive; the app decides|
|A rule that units never move|A business rule of the client app, not of the framework|
|Only the GUID in the URL|Unreadable|
|Framework check only, for higher units|Manual SQL or an import could store a wrong combination unnoticed|

## Consequences
- Build: #296 unit types and filters, #297 members and visibility, #302 lists over units, #298 create, rename, archive and the unit in the path, #299 breadcrumb.
- Levels defined by a tenant come later (#300) and use the own unit only.
- A ready-made move is a later issue when an app needs it.
