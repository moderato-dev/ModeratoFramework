# ADR-0043: IDs assigned elsewhere: own local type naming its owner, no `New`

Accepted · backend · 2026-12-16

Amends ADR-0023 (typed IDs) when accepted. Follows #26.

## In short
- **Case:** a module stores an ID another module or system assigns (Payments keeps Reservations' order ID, Reservations keeps Catalog's performance ID, Payments keeps the PSP's reference). With #26 every `Guid` ID states a `GuidKind` and gets `New`, so Payments could invent an order ID.
- **Decision:** the module declares its **own local type** in its `Domain.Shared` and names the owner in the attribute: **`[StronglyTypedId(Owner = "reservations")]`** (marker decided by the owner, 2026-12-16). That means no `GuidKind`, **no `New`**, never value-generated in the database (also `int`/`long`), for every value type. `From` stays (conversion and storage).
- **Crossing modules:** the wire is the primitive (ADR-0023), so contracts stay independent; a handler converts at the module edge (`OrderId.From(e.OrderId.Value)`); the owner's type never enters the consumer's `Domain`.
- **External systems:** same marker with the system as owner (`Owner = "psp"`); a `string` ID when it is opaque, a value object (ADR-0042) when its format must be checked; uniqueness includes the tenant and provider when they scope it.
- **Deleted owners:** no database foreign keys across modules (own schema each); the consumer reacts to the owner's integration event when it must, otherwise it accepts a dangling reference and treats it as "unknown".
- **No extra analyzer now:** without `New`, inventing a value means writing `From(Guid.NewGuid())`, which is visible in review; an analyzer follows only if a gap shows it is needed.
- **Why:** DDD's "reference other aggregates by identity" plus ADR-0001's contracts-only coupling; survives a module → service split, kind migrations of the owner and multi-tenancy without shared assemblies.

## Context
- Owner, 2026-12-16 (#26): "I didn't think about this case. Do research and think of future usage, problems to find the best solution."
- Ticketing today: `Payments.Domain.Shared/Payments/OrderId.cs` ("Reservations' order ID, as Payments knows it"), `Reservations.Domain.Shared/Seatings/PerformanceId.cs` ("the same Guid as Catalog's performance"), `Payment.ProviderReference` (`string?`, the PSP's session reference). Reservations publishes `OrderCheckoutRequestedIntegrationEvent(Reservations…OrderId OrderId, …)`; Payments converts it with `new OrderId(integrationEvent.OrderId.Value)` and publishes its own `PaymentSucceededIntegrationEvent(Payments…OrderId OrderId, …)`, which Reservations converts back.
- #26 (implemented, ADR-0023 amended): `[StronglyTypedId(GuidKind.V4 | V7 | SqlServerSequential)]` with generated `New()` / `New(TimeProvider)`; a `Guid` ID without a kind is MODID006. A copied ID has no meaningful kind: the copy holder never generates one.
- Boundaries: a module references another only through its `Application.Contracts` (its `Domain.Shared` only next to them; MOD0502, `ModulesReferenceOnlyContracts`); `Domain`/`Domain.Shared` reference only BCL-only assemblies (MOD0503/MOD0504). So Payments' `Domain` cannot use `Reservations.Domain.Shared.Orders.OrderId` at all today. Each module owns its schema (ADR-0001): no foreign-key constraint can point into another module.
- EF Core generates values only for keys of integer or `Guid` CLR type, not for converted ones. `IdentityKeyConvention` (`Moderato.EntityFrameworkCore.Ids`) therefore marks a single-property primary key of an `int`/`long` ID as generated on add (SQL Server identity) and leaves `Guid` and `string` IDs to the domain; explicit `ValueGeneratedNever()` wins. The real risk is a copied `int`/`long` ID used as a single-column key: today it would become an identity column. Copied `Guid` IDs are safe already.
- Literature and libraries:
  - Vernon, *Implementing Domain-Driven Design*, aggregate rule "reference other aggregates by identity"; Evans' bounded contexts with a **published language** and an **anti-corruption layer** at the boundary: each context owns its model of the other's identity; translation happens at the edge.
  - StronglyTypedId (Andrew Lock): the `Guid` template generates `New()` for every `Guid` ID; no notion of a foreign ID.
  - Vogen: no `New`; its "working with IDs" guide has the app write a `GuidFactory<TSelf>` over `IVogen<TSelf, Guid>`; creation is opt-in per type ([docs](https://stevedunn.github.io/Vogen/working-with-ids.html)).
  - EF Core: `ValueGeneratedNever`. NHibernate's `assigned` generator means "the application supplies the ID", which also covers our own `New()` IDs, so "assigned" does not say *who* assigns.

### Future cases checked
|Case|Need|
|-|-|
|Copy of another module's ID (Payments → order, Reservations → performance)|Type safety inside the module, no invention, no dependency on the owner's assemblies in `Domain`|
|Owner changes its `GuidKind` (V7 → SqlServerSequential)|Copies unaffected: they never generate|
|Owner changes the value type (`Guid` → `long`)|A breaking wire change: new message version (ADR-0019); every copy changes with it, found by the compiler at the conversion|
|IDs in integration events|Primitive on the wire; each module's contracts use its own types; consumers convert|
|Module split into a service, microservices (#101)|No shared assembly needed: the wire stays primitive; an HTTP client generated from OpenAPI sees `uuid`/`integer`/`string`|
|External systems (PSP payment ID, ERP number, string keys)|Often `string`, opaque, sometimes format rules, unique per provider account|
|Multi-tenant uniqueness|`Guid`: global; `long` identity: per table; external IDs: per tenant + provider (a tenant may bring its own PSP account) → composite unique index|
|OpenAPI/JSON shape|Unchanged primitive; two local `OrderId` types in two modules cause no schema collision (IDs have no component schema, ADR-0031)|
|Keys|A copied `int`/`long` ID as single-column primary key must not become identity|
|Referenced record deleted or retired by its owner|No cross-module foreign key; the consumer must know whether to react|

## Decision

### Owner decisions (2026-12-16)
- Marker: `[StronglyTypedId(Owner = "<module>")]` (the owner's module name, or a short system name for external systems).

### Rules
- **Own type per module.** A module that stores, queries or publishes another party's ID declares its own `readonly partial record struct` in its `Domain.Shared`, same value type as the owner's.
- **Name the owner.** `[StronglyTypedId(Owner = "reservations")]` (named argument, any value type; the value is the owner's module name, `<M>Names.Module` written as a literal because the consumer's `Domain.Shared` cannot see the owner's constant, or a short system name such as `"psp"`):
  - generator: no `New`; MODID006 (Guid needs a kind) is satisfied by `Owner`; `GuidKind` together with `Owner` is a new generator error;
  - EF Core: `IdentityKeyConvention` skips IDs with an owner (never identity, also `int`/`long`);
  - catalog entry, JSON, OpenAPI, `IParsable`: as every ID; the catalog exposes the owner, so a generated overview or a later check can list cross-module references;
  - the XML summary still says what it is ("Reservations' order ID, as Payments knows it").
- **Convert at the module edge.** Integration-event handlers and outbound adapters convert with `From(other.Value)`; the owner's type stays in the consumer's `Application` (next to the owner's contracts) and never reaches its `Domain`. No implicit conversions between modules' types.
- **External systems.** `[StronglyTypedId(Owner = "psp")] public readonly partial record struct PspPaymentReference(string Value);` when opaque; a `[ValueObject<string>]` (ADR-0042, package `Moderato.StronglyTypedValues`) when the format must be checked at the edge (an ERP number pattern). `string` IDs state their column length in the module's constants. The unique index includes `TenantId` and the provider when they scope the ID.
- **When the owner deletes or retires the record.** No database foreign key crosses modules. Guidance:
  - The owner prefers a state (`Cancelled`, `Archived`) over a hard delete for anything other modules reference, and publishes an integration event for it (`OrderCancelled`, `PerformanceCancelled`).
  - A consumer whose own state depends on it subscribes and reacts in its own transaction (Payments cancels or refunds on `OrderCancelled`; Reservations closes sales on `PerformanceCancelled`).
  - Otherwise the reference may dangle: the consumer never joins across modules, and shows a missing owner record as "unknown" (a sync call to the owner's contracts that returns not found).
  - Personal-data erasure follows the same path: the owner publishes the event, each module erases its copies.
- **No fresh-value analyzer for now.** Without `New`, the only way to invent a value is `From(Guid.NewGuid())` or similar, which is explicit and visible in review. An analyzer follows (gap issue) only if Ticketing or an app shows it happens.
### Marker options considered (owner chose `Owner`)

|Option|For|Against|
|-|-|-|
|**`Owner = "reservations"`** (chosen)|States who assigns as data: readable, the catalog can list cross-module references, works for modules and external systems, every value type|A string literal nobody checks (a later test could compare it with known module names)|
|`AssignedElsewhere = true`|Says exactly what it means; boolean, no data to keep right|The owner lives only in the XML comment|
|`Assigned = true` (first draft)|Short; echoes ORM wording|Ambiguous: NHibernate's "assigned" means the application supplies the ID, which our own `New()` IDs also do|
|`Generated = false` / `NotGenerated`|Close to EF `ValueGeneratedNever`|Reads as a database setting; our own Guid IDs are not database-generated either|
|`GuidKind.None` / `GuidKind.Copy`|One enum, no new argument|A copied `int`/`long` ID needs the same rule (identity); "kind" describes how a Guid is made|
|`[ForeignId]` / `Foreign = true`|Common speech|Collides with "foreign key", which also covers references inside a module (they use the owner's own type)|
|`External = true`|Clear for PSP/ERP|Misleads for another module of the same app|

## Rejected
|Alternative|Why|
|-|-|
|Status quo after #26: copy with a `GuidKind` and `New`|Lets a module invent an ID it does not own; the kind is fiction for a copy|
|Use the owner's type through its `Domain.Shared` in the consumer's `Domain`|Breaks MOD0502/MOD0503 (Domain is BCL-only, modules meet through contracts); a rename or move in the owner ripples into the consumer's domain; a later service split needs a shared package|
|Shared kernel assembly with cross-module IDs|Couples releases of all modules (ADR-0001); grows into a shared domain|
|Primitive (`Guid OrderId`) for foreign references|Swappable arguments, the problem ADR-0023 solves|
|Generic reference type (`Ref<TOwner>`, `ExternalId<T>`)|Needs the owner's type, i.e. the dependency above|
|Implicit conversions between the two modules' types|Needs one module to see the other's type; hides the boundary|
|Cross-module foreign-key constraints|Each module owns its schema and may move to its own database (ADR-0001)|
|Fresh-value analyzer now|No gap shows the need; without `New` the invention is explicit in review|

## Consequences
- Ticketing: Payments' `OrderId` and Reservations' `PerformanceId` get an `Owner`; `ProviderReference` may become `PspPaymentReference` (gap issue).
- Generator (no `New`, MODID006 relaxed, new error for `GuidKind` + `Owner`), `IdentityKeyConvention` and the catalog change with ADR-0023's amendment; skills (`dotnet-backend` IDs, module boundaries) gain one rule: "an ID you store but don't own: own type naming its owner, convert at the edge, react to the owner's events or accept a dangling reference".
- More small types (one per module per foreign ID), accepted: they are one line each and document the dependency.
