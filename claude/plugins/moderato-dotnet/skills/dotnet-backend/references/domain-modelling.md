# Domain modelling

## Aggregates
- Always valid; small; derive from `AggregateRoot` (version + domain events).
- One action changes one aggregate. The rule lives where the change happens; other aggregates are read and passed in.
- Domain methods as pure as possible: data and `TimeProvider` passed in.
- No god aggregates, no `XxxManager`, no generic "domain services".

## Guards
- At the edge (raw → typed): return `Result`.
- Inside the domain: values are valid; a violation is a bug → throw.

## IDs
- Strongly typed record structs, generic over the underlying type; `Moderato.Ids.Generators` adds `IParsable` and `IId<TSelf, TValue>`, plus a catalog per assembly (`BankingIds.Catalog`).
- Register the catalog in the module: `services.AddIds(BankingIds.Catalog)`. API (JSON, OpenAPI) and database (EF converters) read it via a visitor; nothing per ID by hand.
- SQL default: `int`/`long` identity. `Guid` (v7) when the use case needs the ID before saving; comment why.
- IDs are guessable → authorize every object access (404 if the user may not know it exists).

## Constants
- Limits, lengths, patterns in `Domain.Shared`; reused by domain, data annotations, EF configuration, lookups.

Code: [example-domain.md](example-domain.md).
