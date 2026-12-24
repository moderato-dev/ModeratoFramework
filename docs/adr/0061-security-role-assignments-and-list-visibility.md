# ADR-0061: Role assignments on fixed levels, and lists filtered by the user's units

Accepted · security · 2026-12-23

## Context
- Roles live on levels: the app, a tenant, a unit (#220). A teacher sees only the lists of the own classes, a main teacher sees all classes; not every role fits every level.
- ADR-0039 settles permissions and role providers, ADR-0049 the check on one loaded resource. Missing: where a role is assigned, what passes down, and how lists are filtered.
- Measured on 10k units, 100k users, 500k assignments, 1M rows (EF Core 11, SQL Server 2022, shared 2-vCPU machine; branch `spike/220-role-benchmark`):

|List filter|First page|Count|
|-|-|-|
|`EXISTS` on the assignments per row|0.4–25 s|up to > 60 s|
|User's units as `IN` lists on keys stored on the row|10–90 ms|9–160 ms|
|Precomputed table of visible units|10–970 ms|2–80 ms, 2.5M extra rows|
- Terms: the framework only knows units. Workspace and Project in the examples are unit types named by an app (Studio); each app inherits and names its own.

## Decision
**Assignment**
- Subject = a user. Groups come later with their own migration (#249).
- Fixed columns per level (tenant, unit levels) with a check constraint; no generic scope, no relationship engine (OpenFGA, SpiceDB).
- Code declares per role on which levels it may be assigned. A role passes down to lower levels by default; a role can opt out ("this level only").
- Not in the first version: an exception per assignment, start and end dates, roles on one resource (ID-29).
- At most 500 direct assignments per user and level (the largest number measured); the app can raise it to 1,000. Checked when assigning; the message advises a role one level higher.

**Checks**
- One access resolver loads the user's assignments once per request (one index: user + tenant). Permission checks, menus and list filters read that set. No cache of assignments across requests: a revoked role works from the next request.
- Role → permissions stays in memory (ADR-0039).
- A menu item shows when the user has the permission on any level; the list behind it shows only what the user may see.

**Lists**
- A user with the permission on the whole tenant gets no unit filter, only the tenant filter.
- Everyone else: `ProjectId IN (…) OR WorkspaceId IN (…)`, from the resolver's set, before paging. Never an `EXISTS` on assignments per row; a convention test guards it.
- Visibility depends on the role and comes on top of the isolation filters, which cannot be switched off (#295).

**Higher keys on a row: the app chooses per entity**
|Situation|Choice|
|-|-|
|Fixed levels in code, entity is listed across a level ("everything in my workspace")|Store the higher keys: fastest. Only when the app does not move units: a move must update every record below (ADR-0065)|
|Entity is only listed inside its own unit|Own key only|
|Levels defined by the tenant at runtime (#300, later)|Own key only: a column per level is impossible|

- Without a stored higher key, the framework expands a role on a higher level to unit ids from a cached unit table, evicted when a unit is created or archived. Only for small units: up to 1,000 ids. Above that a clear error asks to store the higher key: the list is a question on the higher level, so the row must know that level.
- How levels defined by a tenant list large units is settled in #300.
- Each stored key needs an index `(TenantId, <key>, <sort column>)`.

## Rejected
|Alternative|Why|
|-|-|
|Generic scope (type + id)|No foreign keys, every query needs the type|
|Relationship engine|Extra service; fixed levels are a join, not a graph|
|`EXISTS` per row|Measured: up to 25 s for a first page|
|Precomputed table of visible units|Not faster, 2.5M rows to keep in sync|
|Send thousands of ids as one JSON list|Solves the transport only; the database still filters on every value|
|Always store all higher keys|Impossible with levels a tenant defines; the app decides|

## Consequences
- Built in #230: a role row has a tenant column and one unit column for every unit type (a unit id is unique over all types), so a new unit type needs no migration.
- #230 builds the database role provider, #297 members, inheritance and the list filter, #295 settles the unit model.
- The skill for lists carries the choice table above.
- An app that outgrows the 1,000 ids needs a migration that fills the higher key.
- Giving a role on a unit needs the permission to manage roles there, and below it for a role that passes down.
- Measured in #297 with `TenantId` as a parameter (1M rows, 10k units, 10 workspaces, SQL Server 2022, shared 4-vCPU machine; median):

|List|First page|Page 40|Count|
|-|-|-|-|
|Workspace, higher key stored|2 ms|2 ms|18 ms|
|Workspace, expanded to 1,000 units|48 ms|192 ms|97 ms|
|Whole tenant, 500 units of the user|16 ms|171 ms|28 ms|
|Whole tenant, no unit filter|1 ms|1 ms|72 ms|

- Loading 10k units into the cached unit table: 86 ms, at most once per second, tenant and instance.
- Not measured: Azure SQL.
