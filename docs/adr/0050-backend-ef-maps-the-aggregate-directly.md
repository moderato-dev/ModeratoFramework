# ADR-0050: EF Core maps the aggregate directly; children are owned child tables

Accepted · backend · 2026-12-20

Ticketing review round 2, item 14 (#216). Narrows ADR-0003 ("storage model may differ").

## Context
- Every Ticketing aggregate had a row class (`OrderRow`, `SeatingRow`, …) copying to and from the domain (`ToDomain()`/`ApplyFrom()`): two shapes per aggregate, mapping code an AI writes and breaks.
- Child lists were stored as hand-serialized JSON strings (`JsonSerializer` in a row): no columns, no constraints, invisible to audit, tenant and schema checks. No ADR decided it.
- EF Core maps private setters, backing fields (`_lines`), private constructors and value converters; `OwnsMany` gives a child table loaded and saved with its owner.

## Decision
- **Default: EF Core maps the aggregate itself.** `DbSet<Account>`; `HasVersion()` (no argument: `AggregateRoot.Version` is the concurrency token, `Events` is not mapped); repository `GetAsync` loads it tracked, `SaveAsync` → `db.SaveAggregateAsync(aggregate, ct)` (adds a new one, checks the loaded version). No `Row` class, no `ToDomain`/`ApplyFrom`, no `FromStorage` factory for EF.
- **Children → owned child tables:** `OwnsMany(o => o.Lines, line => { line.ToTable("OrderLines"); line.WithOwner().HasForeignKey("OrderId"); … })`; the domain keeps `private readonly List<OrderLine> _lines` behind `IReadOnlyList<OrderLine> Lines`. A child table gets `IsTenantOwned()` (column + guard; filtered through its owner) and `HasAuditColumns()` like the root. Any change of a child raises the root's version.
- **Value objects:** a generated value object or ID is one column (`UseStronglyTypedValues`); a small multi-field value is `ComplexProperty` or `OwnsOne` (columns on the owner's table).
- **JSON only via EF Core:** `OwnsMany(...).ToJson()` / `ComplexProperty(...).ToJson()` for a value list that is never queried or constrained; a list of plain values (`List<string>`, `List<Guid>`) is an EF Core primitive collection (`PrimitiveCollection(...)`, its own JSON column). Never `JsonSerializer` in infrastructure to fill a string column.
- **Opt-in: a separate persistence model** (`<Aggregate>Row`, `HasVersion(r => r.Version)`, `SaveAggregateAsync(row, aggregate, ct)`) only when the table shape cannot follow the domain (legacy table, event-sourced snapshot); say why in the repository's summary.

## Rejected
|Alternative|Why|
|-|-|
|Row class per aggregate (the old default)|Two shapes, copy code both ways, every new field in four places|
|Hand-serialized JSON column for children|No constraints or queries; skips audit, tenant and schema checks; hidden format|
|Children as separate aggregates/entities with `HasMany`|Loaded and saved on their own; the aggregate boundary leaks|
|EF Core `ToJson()` for every child list|Fine for value lists; a child with identity or constraints wants a table|

## Consequences
- Domain classes carry a private parameterless constructor (or one EF Core can bind) and private setters; EF Core needs no attributes.
- Framework: `HasVersion()` and `SaveAggregateAsync(aggregate, ct)` (Concurrency), `HasAuditColumns()` and `IsTenantOwned()` on `OwnedNavigationBuilder` (Auditing, MultiTenancy); the tenant filter skips owned types (their owner's filter applies).
- Breaking for apps that follow the old skill (pre-1.0): row classes may stay (opt-in path), new code maps directly.
- Ticketing: row classes removed; child lists moved from JSON columns to child tables (migration per module).
