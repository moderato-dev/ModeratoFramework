# ADR-0003: Repository without IQueryable

Accepted · backend · 2026-12-07

## Context
- Passing `IQueryable` around spreads queries over all layers; slow queries become untraceable.

## Decision
- Domain defines repository interfaces; implementation in `Infrastructure.Database`.
- Never return `IQueryable`; no lazy loading; results fully materialized.
- Write: whole aggregate. Read: specific queries in the database project, plain SQL allowed; frontend filters travel as data.
- Storage model may differ from the domain model (narrowed by ADR-0050: EF Core maps the aggregate directly by default).

## Rejected
|Alternative|Why|
|-|-|
|DbContext in handlers|Queries everywhere, storage = domain shape|
|Generic repository|Leaks query semantics|

## Consequences
- One place for every query; extra mapping code.
