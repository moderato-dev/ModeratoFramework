# Domain modelling

## Aggregates
- Always valid; small; derive from `AggregateRoot` (`Version`, `Raise`, `DequeueEvents`). Banking has two: `Customer` and `Account` (each its own repository and version).
- One action changes one aggregate. A rule that needs another aggregate reads it and gets it passed in (`Account.Open(customer, openAccounts, name, time)`). A rule the other aggregate guards: it marks itself with `MarkChanged()`. Creating one along with the change: one save ([reliability.md](reliability.md#transaction-boundary)).
- Static factories: `Open`/`Register` create (version 0, raise events); `FromStorage(...)` rebuilds without checks (tests build on it; EF Core loads through the private constructor, ADR-0050). No public constructors.
- Domain methods as pure as possible: data and `TimeProvider` passed in.
- A rule that can fail returns `Result<TError>` / `Result<T, TRuleError>`; a command that cannot fail returns `void`.
- No god aggregates, no `XxxManager`, no generic "domain services".

## Guards
- At the edge (raw → typed value object): `Create` returns `Result<T, <Aggregate>Errors.Invalid<X>>`; `From` (generated value objects) or `FromStorage` (hand-written records, aggregates) skips the check.
- Null guards only at the edge: endpoints, message and job input, external clients (their responses). Application and domain trust nullable reference types (CA1062 off): no `ThrowIfNull` (MOD0505). Unsure whether a value can be null → declare it nullable (`T?`) → the compiler makes the caller check.
- A value from outside the aggregate (request, message, job, another module) → `Create` returns a `Result`, whoever calls: endpoint attributes only run over HTTP. No throwing public constructor for such a value. The caller decides: endpoint → 400, event handler → `MessageOutcome.From(error)`.
- Inside the domain: values are valid; a broken invariant is a bug → throw.

<!-- snippet: amount invalid-value-in-a-message -->
```csharp
// Banking.Domain/Accounts/Amount.cs — hand-written value object: Create for every value from outside, FromStorage does not check again.
public readonly record struct Amount
{
    private Amount(decimal value) => Value = value;

    public decimal Value { get; }

    public static Result<Amount, AccountErrors.InvalidAmount> Create(decimal value)
    {
        if (value <= 0)
            return new AccountErrors.InvalidAmount(AmountProblem.NotPositive);

        if (value > (decimal)AccountConstants.MaxAmount)
            return new AccountErrors.InvalidAmount(AmountProblem.TooLarge);

        if (decimal.Round(value, 2) != value)
            return new AccountErrors.InvalidAmount(AmountProblem.TooManyDecimals);

        return new Amount(value);
    }

    public static Amount FromStorage(decimal value) => new(value);
}

// Banking.Application/Accounts/EventHandlers/BookTransferEntry.cs — an event handler: no endpoint checked this value; an invalid one is dead-lettered with its reason
var amount = Amount.Create(integrationEvent.Amount);
if (amount.IsFailure)
    return MessageOutcome.From(amount.Error);
```

## Errors
- One `static partial` class per aggregate in `Domain.Shared/<Aggregate>/Errors/` (`AccountErrors`), a nested sealed record per error (`AccountErrors.NotFound(id)`), derived from its error kind: `RuleViolationError("<area>.<kebab-code>")` (MOD0107); parameters are typed properties, domain identity only, never request field names. A reason is an enum (`AccountNameProblem`), not a string: the translation `select`s on its kebab-case name. Details: [results-and-errors.md](results-and-errors.md).

## Domain events
- `sealed record X(...) : IDomainEvent` in `Domain`; raised by the aggregate with `Raise`, dequeued by the repository on save.
- Stay in the module; the `IDomainEventHandler<T>` that turns one into an integration event lives in the use case's folder in `Application` (class named after what it does: `PublishAccountOpened`, CA1724). See [messaging.md](messaging.md).

## IDs
- `[StronglyTypedId] public readonly partial record struct CustomerId(long Value);` in `Domain.Shared`; `Moderato.StronglyTypedValues.Generators` adds `IId<TSelf, TValue>`, `IParsable` and `<Module>StronglyTypedValues.Catalog` (`BankingStronglyTypedValues.Catalog`) per assembly. `TValue`: `int`, `long`, `Guid`, `string`.
- Register once in `Install`: `services.AddStronglyTypedValues(BankingStronglyTypedValues.Catalog)`. OpenAPI and EF Core read the catalog (no per-ID code); JSON (API, messages, job arguments) uses the generated `[JsonConverter]`, routes and query strings the generated `IParsable`.
- An ID has no validation (`From`, parsing and JSON accept every value); a value with rules is a value object.
- Typed IDs everywhere in code: routes (`CustomerId customerId`), contracts (`required AccountId AccountId`), aggregates. On the wire they are primitives (`42`, `"0193…"`).
- Default `long` identity (`CustomerId`); a `Guid` when the ID is needed before the insert (`AccountId.New(time)`).
- A `Guid` ID states its kind: `[StronglyTypedId(GuidKind.SqlServerSequential)]` for a SQL Server key (v7 is out of insert order there), `GuidKind.V7` when it is ordered elsewhere, `GuidKind.V4` when it must not reveal its time. The generator adds `New`.
- An ID you store but do not own (another module's order ID, a PSP reference): own type in your `Domain.Shared` naming the owner, `[StronglyTypedId(Owner = "reservations")]` (module name as a literal, or `"psp"`): no `New`, no `GuidKind`, never an identity column. Convert at the module edge (`OrderId.From(e.OrderId.Value)`); the owner's type never enters your `Domain`. No foreign key across modules: react to the owner's integration event (`OrderCancelled`) or accept a dangling reference shown as "unknown" (ADR-0043).
- IDs are guessable → authorize every object access (404 if the caller may not know it exists).

## Value objects
- One primitive with rules: generated in `Domain.Shared`, `[ValueObject<string>] public readonly partial record struct EmailAddress;` with `private static CustomerErrors.InvalidEmailAddress? Validate(string value)` (+ optional `Normalize`). No parameter list: the generator owns the constructor and `Value` (MODVO004). Example: `CustomerName` ([example-domain.md](example-domain.md)).
- The edges validate, the domain receives valid values: JSON bodies, messages and job arguments through the generated converter (invalid → 400 naming the field / poison message), route and query values through `TryParse` (generic 400; bind `string` and call `Create` when the specific message matters), the database through `From` (no validation).
- Contract members of a value-object type are required: a positional parameter or `required` (System.Text.Json leaves an absent member `default`); optional = `EmailAddress?`.
- Multi-field values (amount + currency, address) stay hand-written records with `Create` / `FromStorage`.
- `TValue`: `string`, `int`, `long`, `decimal`, `Guid`, `DateOnly`. Details: [Moderato.StronglyTypedValues.Generators](../../packages/references/Moderato.StronglyTypedValues.Generators.md).

## Constants
- Limits, lengths, patterns in `Domain.Shared` (`AccountConstants`); reused by domain, data annotations, EF configuration, migrations, lookups.
- Text lengths: `StringLengths` (`Moderato.Contracts`): `Code` 64 · `Name` 128 · `Email` 256 · `Description` 2000 · `Url` 2048. A module constant only where a length differs (`DiscountCodeConstants.CodeMaxLength`).

Code: [example-domain.md](example-domain.md).
