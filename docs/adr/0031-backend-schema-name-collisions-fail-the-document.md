# ADR-0031: Schema name collisions fail the OpenAPI document

Accepted · backend · 2026-12-11

Amendment decided 2026-12-16: one OpenAPI document per module + combined (#85)

## Context
- Schema names are the simple type name: Catalog's and Reservations' `TicketType` became one schema silently; with different values one module would describe the other's enum.

## Decision
- Building the document fails naming both types when two contract types share a simple name. Fix: a module-prefixed contract type (`ReservationsTicketType`) or `CreateSchemaReferenceId` in `AddModeratoOpenApi`'s `configure`.
- The HEAD operation of `MapGetAndHead` gets a unique operation id (`Head<Name>`), so a typed client generates.

## Rejected
|Alternative|Why|
|-|-|
|Prefix every schema with its module|Ugly names in every client for a rare clash|
|Last one wins|Silent wrong contract|

## Consequences
- A collision is found at `dotnet build`, not by a client developer.
