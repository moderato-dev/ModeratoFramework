# ADR-0043: IDs assigned elsewhere: own local type, `Assigned`, no `New`

Proposed · backend · 2026-12-16

Amends ADR-0023 (typed IDs) when accepted. Follows #26.

## In short
- **Case:** a module stores an ID another module or system assigns (Payments keeps Reservations' order ID, Reservations keeps Catalog's performance ID, Payments keeps the PSP's reference). With #26 every `Guid` ID states a `GuidKind` and gets `New`, so Payments could invent an order ID.
- **Decision:** the module declares its **own local type** in its `Domain.Shared` and marks it **`[StronglyTypedId(Assigned = true)]`**: no `GuidKind`, **no `New`**, never value-generated in the database, for every value type (`Guid`, `long`, `int`, `string`). The XML summary names the owner. `From` stays (conversion and storage).
- **Crossing modules:** the wire is the primitive (ADR-0023), so contracts stay independent; a handler converts at the module edge (`OrderId.From(e.OrderId.Value)`); the owner's type never enters the consumer's `Domain`.
- **External systems:** same marker; a `string` ID when it is opaque, a value object (ADR-0042) when its format must be checked; uniqueness includes the tenant and provider when they scope it.
- **Guard:** a new analyzer rule (the "fresh-value rule"; ID given when built) flags making a fresh value for an assigned ID (`From(Guid.NewGuid())`, `From(Guid.CreateVersion7(...))`, `new X(Guid.NewGuid())`) outside tests.
- **Why:** DDD's "reference other aggregates by identity" plus ADR-0001's contracts-only coupling; survives a module → service split, kind migrations of the owner and multi-tenancy without shared assemblies.

## Context
- Owner, 2026-12-16 (#26): "I didn't think about this case. Do research and think of future usage, problems to find the best solution."
- Ticketing today: `Payments.Domain.Shared/Payments/OrderId.cs` ("Reservations' order ID, as Payments knows it"), `Reservations.Domain.Shared/Seatings/PerformanceId.cs` ("the same Guid as Catalog's performance"), `Payment.ProviderReference` (`string?`, the PSP's session reference). Reservations publishes `OrderCheckoutRequestedIntegrationEvent(Reservations…OrderId OrderId, …)`; Payments converts it with `new OrderId(integrationEvent.OrderId.Value)` and publishes its own `PaymentSucceededIntegrationEvent(Payments…OrderId OrderId, …)`, which Reservations converts back.
- #26 (implemented, ADR-0023 amended): `[StronglyTypedId(GuidKind.V4 | V7 | SqlServerSequential)]` with generated `New()` / `New(TimeProvider)`; a `Guid` ID without a kind is MODID006. A copied ID has no meaningful kind: the copy holder never generates one.
- Boundaries: a module references another only through its `Application.Contracts` (its `Domain.Shared` only next to them; MOD0502, `ModulesReferenceOnlyContracts`); `Domain`/`Domain.Shared` reference only BCL-only assemblies (MOD0503/MOD0504). So Payments' `Domain` cannot use `Reservations.Domain.Shared.Orders.OrderId` at all today.
- EF Core makes a single-column `int`/`long` key an identity column by convention and treats `Guid` keys as client-generated; a copied ID used as (part of) a key must be `ValueGeneratedNever()`.
- Literature and libraries:
  - Vernon, *Implementing Domain-Driven Design*, aggregate rule "reference other aggregates by identity"; Evans' bounded contexts with a **published language** and an **anti-corruption layer** at the boundary: each context owns its model of the other's identity; translation happens at the edge.
  - StronglyTypedId (Andrew Lock): the `Guid` template generates `New()` for every `Guid` ID; no notion of a foreign ID.
  - Vogen: no `New`; its "working with IDs" guide has the app write a `GuidFactory<TSelf>` over `IVogen<TSelf, Guid>`; creation is opt-in per type ([docs](https://stevedunn.github.io/Vogen/working-with-ids.html)).
  - EF Core: `ValueGeneratedNever`; Hibernate/NHibernate call an application-supplied identifier generator `assigned`.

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
|Keys|A copied ID as primary key (one seating per performance) must not become identity or client-generated|
|Analyzers|Forbid inventing a value for a copied ID|

## Decision
- **Own type per module.** A module that stores, queries or publishes another party's ID declares its own `readonly partial record struct` in its `Domain.Shared`, same value type as the owner's.
- **Mark it assigned.** `[StronglyTypedId(Assigned = true)]` (named argument, any value type):
  - generator: no `New`; MODID006 (Guid needs a kind) is satisfied by `Assigned`; `GuidKind` together with `Assigned = true` is a new generator error;
  - EF Core visitor: `ValueGeneratedNever()` when the ID is (part of) a key, also for `int`/`long`;
  - catalog entry, JSON, OpenAPI, `IParsable`: as every ID.
  - The XML summary names the owner ("Reservations' order ID"); the type name may repeat the owner's (`OrderId`) or say more (`PspPaymentReference`).
- **Convert at the module edge.** Integration-event handlers and outbound adapters convert with `From(other.Value)`; the owner's type stays in the consumer's `Application` (next to the owner's contracts) and never reaches its `Domain`. No implicit conversions between modules' types.
- **External systems.** `[StronglyTypedId(Assigned = true)] public readonly partial record struct PspPaymentReference(string Value);` when opaque; a `[ValueObject]` (ADR-0042) when the format must be checked at the edge (an ERP number pattern). `string` IDs state their column length in the module's constants. Uniqueness index includes `TenantId` and the provider when they scope the ID.
- **Fresh-value rule** (new analyzer) (warning, error with strict analysis): constructing an assigned ID from a fresh value (`Guid.NewGuid()`, `Guid.CreateVersion7(...)`, `SqlServerSequentialGuid.Create(...)`) outside test projects. Test data keeps using `From`.
- **Naming of the marker** (owner's choice; recommended first):

|Option|For|Against|
|-|-|-|
|**`Assigned = true`**|Says who makes the value (someone else); matches EF `ValueGeneratedNever` and the ORM term "assigned"; works for every value type|An unfamiliar word for "foreign"|
|`GuidKind.Assigned` / `GuidKind.None`|One enum, no new argument|A copy of a `long` or `string` ID needs the same rule (EF identity); "kind" describes how a Guid is made, a copy makes none|
|`[ForeignId]` / `Foreign = true`|Common speech|Collides with "foreign key", which also applies to references inside a module (they use the owner's own type)|
|`External = true`|Clear for PSP/ERP|Misleads for another module of the same app|
|`[ReferenceId]`|Echoes "reference by identity"|Every stored ID of another aggregate is a reference, also inside the module|

## Rejected
|Alternative|Why|
|-|-|
|Status quo after #26: copy with a `GuidKind` and `New`|Lets a module invent an ID it does not own; the kind is fiction for a copy|
|Use the owner's type through its `Domain.Shared` in the consumer's `Domain`|Breaks MOD0502/MOD0503 (Domain is BCL-only, modules meet through contracts); a rename or move in the owner ripples into the consumer's domain; a later service split needs a shared package|
|Shared kernel assembly with cross-module IDs|Couples releases of all modules (ADR-0001); grows into a shared domain|
|Primitive (`Guid OrderId`) for foreign references|Swappable arguments, the problem ADR-0023 solves|
|Generic reference type (`Ref<TOwner>`, `ExternalId<T>`)|Needs the owner's type, i.e. the dependency above|
|Implicit conversions between the two modules' types|Needs one module to see the other's type; hides the boundary|

## Consequences
- Ticketing: Payments' `OrderId` and Reservations' `PerformanceId` get `Assigned = true`; `ProviderReference` may become `PspPaymentReference` (gap issue).
- The generator, EF visitor and analyzers (MODID006 relaxed, fresh-value rule, Assigned-with-GuidKind error) change with ADR-0023's amendment; skills (`dotnet-backend` IDs, module boundaries) gain one rule: "an ID you store but don't own: own type, `Assigned = true`, convert at the edge".
- More small types (one per module per foreign ID), accepted: they are one line each and document the dependency.
