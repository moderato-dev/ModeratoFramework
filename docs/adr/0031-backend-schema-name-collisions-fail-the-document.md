# ADR-0031: Schema name collisions fail the OpenAPI document

Accepted · backend · 2026-12-11

Amended 2026-12-24 (#85, owner decision #67 of 2026-12-15): one OpenAPI document per module plus a combined one; the collision check remains inside one module.

## Context
- Schema names are the simple type name: Catalog's and Reservations' `TicketType` became one schema silently; with different values one module would describe the other's enum.

## Decision
- **One document per module** with endpoints, `openapi/<module>.json` (kebab-case name): only the operations of its route group, so types of two modules cannot collide. Each module's client is generated from its own document (ADR-0048).
- **A combined document** (`v1`, `openapi/<Host>.json`) for consumers outside the app: every operation, and the schema of a module's type starts with the module (`CatalogTicketType`), decided by the type's namespace, so adding a module never renames a schema. Shared types (`ProblemDetails`) keep their name.
- The host adds them after its last module: `AddModeratoOpenApiDocuments((name, configure) => builder.Services.AddOpenApi(name, configure))`. The lambda keeps `AddOpenApi` in the host project, where the native XML comment generator intercepts it (#86). A module added later fails the start.
- Within one document two contract types with one simple name fail it, naming both. Fix: rename one, or `CreateSchemaReferenceId` in `AddModeratoOpenApi`'s `configure`.
- The HEAD operation of `MapGetAndHead` gets a unique operation id (`Head<Name>`), so a typed client generates.

## Rejected
|Alternative|Why|
|-|-|
|One document, every schema prefixed|Ugly names in every client for a rare clash; the prefix stays in the combined document only|
|One document, a collision between modules fails|A module would have to rename its type because of another module (until #85)|
|Prefix only the names that collide|Adding a module would rename a published schema|
|Last one wins|Silent wrong contract|

## Consequences
- A collision is found at `dotnet build`, not by a client developer.
- A change in one module changes its own document and client folder, and the combined document.
- Shared types are repeated per module document and client (`ProblemDetails`): generated, not maintained.
- The build does not delete the document of a removed module; the convention test `ServingTheBuiltOpenApiDocument` names it.
