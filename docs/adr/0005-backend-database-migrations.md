# ADR-0005: Migrations: EF code-first or FluentMigrator

Proposed · backend · 2026-12-07

## Context
- Migrations per module. EF designer files duplicate the model; many migrations → slow builds.
- Storage model may differ from domain model (ADR-0003).

## Options
|Option|Pro|Con / requirement|
|-|-|-|
|EF Core code-first|Generated, fast start|Periodic migration zero (squash to new baseline)|
|FluentMigrator / DbUp|Independent of the model|Database tests that verify schema vs storage model|

## Decision
- Open; decide after a trial in the first project.

## Consequences
- Either way: per module, run in CI against a real database, combined with tenant data migrations.
