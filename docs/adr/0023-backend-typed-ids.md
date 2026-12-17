# ADR-0023: Typed IDs: attribute, catalog, JSON

Accepted · backend · 2026-12-11

Amendment decided 2026-12-16: `AddStronglyTypedIds`, `[StronglyTypedId]`, Guid kinds, value objects (#25, #26, #27)

## Context
- Primitive IDs (`long customerId, Guid accountId`) swap silently; every layer needs routes, JSON, OpenAPI and EF converters per ID.
- Generation is allowed for translations and IDs only (ADR-0012); wiring stays explicit.

## Decision
- An ID is `[StronglyTypedId] public readonly partial record struct CustomerId(long Value);` in `Domain.Shared`; `TValue` is `int`, `long`, `Guid` or `string`; only a `readonly partial record struct` is accepted (generator error otherwise). The generator adds `IId<TSelf, TValue>`, `IParsable`/`ISpanParsable` (invariant culture) and one catalog per assembly, `<Module>StronglyTypedIds.Catalog`. Same words for attribute, catalog and registration (`Add*` everywhere).
- The module registers it: `services.AddStronglyTypedIds(BankingStronglyTypedIds.Catalog)` (`params`: several catalogs in one call). Each layer walks the catalog with a visitor (`Visit<TId, TValue>()`, no reflection): ASP.NET Core JSON + OpenAPI, EF Core converters (`UseStronglyTypedIds`), messages and job arguments (converters from every registered `IIdCatalog`).
- An ID has no validation: `From`, parsing and JSON accept every value of `TValue`. A value with rules is a value object, not an ID.
- Typed in code everywhere (routes, query strings, contracts, rows); primitive on the wire (`42`, `"0193…"`, never `{ "value": … }`); OpenAPI shows the primitive.
- Default `long` identity; a `Guid` when the ID is needed before the insert (Location, event, idempotent replay), said in the type's comment.
- A `Guid` ID states its kind, no default: `[StronglyTypedId(GuidKind.V4 | V7 | SqlServerSequential)]`; the generator adds `New()` (V4) or `New(TimeProvider)` (V7, SqlServerSequential). V4 when the ID must not reveal its time; V7 when it is ordered outside SQL Server; SqlServerSequential for a SQL Server key: SQL Server sorts `uniqueidentifier` on its last 6 bytes first, so a v7 Guid is not in insert order there and splits clustered index pages (`SqlServerSequentialGuid` puts the timestamp in those bytes).
- Route binding uses `IParsable`: an invalid ID is 400; guessable IDs mean object-level authorization on every access.

## Rejected
|Alternative|Why|
|-|-|
|Primitive IDs|Swappable arguments; per-ID plumbing in each layer|
|Strongly typed ID library (StronglyTypedId, Vogen)|Own generator is small, exposes the catalog and visitor each layer needs|
|Reflection to find IDs at start|Not trimming/AOT safe; hidden|
|One default Guid kind (v7)|Randomness matters for some IDs, ordering for others; v7 is out of order on SQL Server|
|EF Core `SequentialGuidValueGenerator`|Generates on insert in the database layer; the domain needs the ID before|

## Consequences
- A new layer or host adds one visitor, not per-ID code.
- EF value converters cannot call a static abstract member inside an expression tree (CS8927): converters go through a generic helper.
