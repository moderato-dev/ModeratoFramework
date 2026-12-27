# Architecture

## Modules
- Split by business domain; the module owns its schema (camelCase, e.g. `banking`), migrations, DbContext, outbox and idempotency store.
- Need data from another module → ask its query ([Reading another module](#reading-another-module)). Something happened others react to → integration event ([messaging.md](messaging.md)).
- A module can later become a service: queries → an `IQueryHandler` over HTTP, events → broker.
- Module names: one constant per module in `Domain.Shared` (`BankingNames.Module` = `"banking"`). The name is the schema and the connection string name, and keys the outbox, idempotency store, jobs, audit policy and message types: camelCase (`customerCare`); routes and permissions use its kebab-case (`customer-care`).

## Projects per module (`dotnet new moderato-module` creates them)
Everything of a module lies in `src/<M>/`, its tests included; `tests/` holds only what spans modules (`<App>.ConventionTests`, `<App>.FlowTests`). Checked by `ModulesKeepTheirProjectsTogether` (ADR-0012).

|Project|Contains|Packages (Layer)|
|-|-|-|
|`<M>.Domain.Shared`|Constants, `[StronglyTypedId]` types, domain errors (`<Aggregate>Errors`) + unions (`<Area>/Errors/`), `locales/*.json`; BCL-only (never `Moderato.Domain`)|`Layer.Domain.Shared`|
|`<M>.Domain`|Aggregates, value objects, ports (repository, integration); domain events in `<Area>/Events/`|`Layer.Domain`|
|`<M>.Application.Contracts`|Requests, responses, queries, integration events: `<Area>/Events/`, `Queries/`, `Requests/`, `Responses/`; permissions|`Layer.Contracts`|
|`<M>.Application`|Handlers, read-store ports, `<Aggregate>Mappings`: `<Area>/`; event handlers and subscribers `<Area>/EventHandlers/`; jobs + args `<Area>/Jobs/`|`Layer.Application`|
|`<M>.Infrastructure.Database`|Rows, DbContext, repositories, read stores (ports in `Application`)|`Layer.Infrastructure.EfCore`|
|`<M>.Database.Migrations`|FluentMigrator migrations of the schema; referenced only by the app's Migrator and tests|`Migrations`|
|`<M>.Infrastructure.<Integration>`|One adapter per outbound integration|`Moderato.Http`|
|`<M>.Api`|One `IEndpoint` class per use case, `<Area>/`|`Layer.Api`|
|`<M>.Module`|`IModule` implementation|`Layer.Module`|
|`<M>.Domain.Tests` · `<M>.IntegrationTests`|The module's tests (`dotnet-testing`); never packed or published|`Layer.Testing`|

## Folders
One folder per aggregate (`<Area>` = the aggregate's plural, `Orders`), never one per use case; namespace = folder. Checked by `FoldersFollowTheAggregate()` ([convention-tests.md](../../dotnet-testing/references/convention-tests.md)).
```
Domain/Orders/                  Order.cs  OrderLine.cs  IOrderRepository.cs  ...
Domain/Orders/Events/           OrderPlaced.cs  OrderPaid.cs  ...
Application.Contracts/Orders/   Events/  Queries/  Requests/  Responses/   (loose: only what two of them use, and permissions)
Domain.Shared/Orders/           OrderId.cs  OrderState.cs  OrderConstants.cs  ...
Domain.Shared/Orders/Errors/    OrderErrors.cs (static class, a nested record per error)  PlaceOrderError.cs (union)  ...
Application/Orders/             PlaceOrderHandler.cs  GetOrderHandler.cs (+ its GetOrderQuery)  IOrderReadStore.cs  OrderMappings.cs  ...
Application/Orders/EventHandlers/  PublishOrderPlaced.cs  MarkOrderPaid.cs  ...
Application/Orders/Jobs/        ExpireHoldJob.cs  ExpireHoldArgs.cs
Api/Orders/                     PlaceOrderEndpoint.cs  FindOrdersEndpoint.cs  ...
```
- Mapping: one `public static class <Aggregate>Mappings` per aggregate in `Application/<Area>/`, hand-written (no mapper library), only domain → DTO; the handler passes the values of a request to the aggregate (`Order.Place(...)`), so no `request.ToOrder()`: `ToResponse(this <Aggregate>)` (+ one per child, `ToResponse(this OrderLine)`) and the list projection `public static readonly Expression<Func<<Aggregate>, <Item>>> ToListItem`, which the read store passes to `ToPagedResultAsync` (projected in SQL). Enforced: MOD0506. Not in the mappings:
  - Id-only response (the new ID, at most with a value the caller needs next): may be built in the handler: `return new PlaceOrderResponse { OrderId = order.Id };`.
  - Projection over a computed row (a count, a sum, a lookup for another response), used by one endpoint only → inline in the read store (`EligibleCustomersReadStore`). Also used elsewhere (e.g. a command handler) → the read store returns a named type of the read layer (`Application/<Area>/`, beside the port), mapped in `<Aggregate>Mappings`.
<!-- snippet: account-mappings -->
```csharp
// Banking.Application/Accounts/AccountMappings.cs — one file per aggregate: ToResponse() and the ToListItem projection the read store pages with.
public static class AccountMappings
{
    public static readonly Expression<Func<Account, AccountListItem>> ToListItem = account => new AccountListItem
    {
        AccountId = account.Id,
        Name = account.Name.Value,
        Balance = account.Balance,
        IsClosed = account.IsClosed,
    };

    public static AccountResponse ToResponse(this Account account) => new()
    {
        AccountId = account.Id,
        CustomerId = account.CustomerId,
        Name = account.Name.Value,
        Balance = account.Balance,
        WithdrawalLimit = account.WithdrawalLimit.Value,
        IsClosed = account.IsClosed,
        OpenedAt = account.OpenedAt,
        Version = account.Version,
    };

    public static BalanceResponse ToBalance(this Account account) =>
        new() { AccountId = account.Id, Balance = account.Balance, Version = account.Version };
}
```

Keep projects small (cacheable builds); a change should touch few projects. Layer direction and module isolation are enforced by analyzers MOD05xx and the module's convention tests ([convention-tests.md](../../dotnet-testing/references/convention-tests.md)).

## Wiring
- `IModule.Install(services, configuration)` (`Moderato.Modularity`) + `IModuleWithEndpoints.MapEndpoints(app)` chaining `.Map<XEndpoint>()` (`Moderato.AspNetCore.Endpoints`); `MapModules()` mounts the module's relative routes at `/api/banking` (framework modules `/api/moderato/<x>`, `Moderato:Modules:<module>:RoutePrefix` overrides) with its tag.
- Core + edges (ADR-0044): `Install` is the core every host runs (also the messaging and job declarations); the web edge is `MapEndpoints`; the worker edge is the subscriptions and jobs, run by whichever host receives (`Host:BackgroundWork`).
- Host: the web host's `Setup/<App>Modules.cs` (called from `Program.cs` as `builder.Add<App>Modules()`; a worker: `AppModules.cs`) adds the modules: `builder.AddReferencedModules()` (generated `AddModule<T>()` per referenced module) or an explicit `builder.AddModule<BankingModule>()` list for a subset (ADR-0044); `HostConventions.EverySubscriptionAndJobHasAHost` checks every subscription and job has a host; host pipeline: [api.md](api.md#host-pipeline).
- `Install` order (copy `tests/Banking/src/Banking/Banking.Module/BankingModule.cs`): `AddStronglyTypedValues` → `AddPermissions` → policies → localization → audit policy → `Add<M>Database` → adapters → handlers (`AddScoped`) → `AddMessaging` → `AddJobs`.
- Explicit extension methods; no runtime scanning; generated registration only at compile time through `AddReferencedModules()` (ADR-0044, #131); no mediator.
- Names (#28): a registration on `IServiceCollection` or a host builder is `Add*` (`AddModeratoJobs`, `Add<M>Database`), `Replace*` when it swaps one already registered (native `services.Replace`; `ReplaceModeratoJobsAdapter` in a test fixture); `Map*`/`Use*` on the app and endpoints stay native; on a Moderato builder `Use*` picks the one implementation (`UseHangfire`), `Add*` adds to a set.

## Handlers
- One per use case; only coordinates: convert input, load, call domain, save. Returns `Result<TResponse, TError>`.
- Fixed contract (`Moderato.Contracts`, ADR-0072): a read is `IQueryHandler<TQuery, TResult>`, a write `ICommandHandler<TCommand, TResult>`; one `HandleAsync(query|command, cancellationToken)`, no other public method (`HandlersImplementTheContract()`).
  - Command = the request itself, or `<UseCase>Command(Id, Request, ExpectedVersion)` when the route or `If-Match` adds something. Query = a record : `IQuery<TResult>`.
  - The record stands above its handler; a query from HTTP (filters, paging) or for other modules is in `Application.Contracts`.
  - PATCH = two handlers: a query for the patch model, a command that saves it.
  - No mediator: inject the handler class, register it with `AddScoped<XHandler>()`.
- No business logic, no generic services/managers. Reuse via value objects or small classes named after the rule.

## Reading another module
- No interface per caller (ADR-0072). The owner puts the query and its answer in `Application.Contracts` and registers its handler as `IQueryHandler<TQuery, TResult>`; read-only, in the caller's scope, so tenant and unit filters hold.
<!-- snippet: get-customer-query get-customer-handler query-for-other-modules -->
```csharp
// Banking.Application.Contracts/Customers/Queries/GetCustomerQuery.cs
public sealed record GetCustomerQuery(
    CustomerId CustomerId
) : IQuery<Result<CustomerResponse, CustomerErrors.NotFound>>;

// Banking.Application/Customers/GetCustomerHandler.cs
public sealed class GetCustomerHandler(
    ICustomerRepository customers
) : IQueryHandler<GetCustomerQuery, Result<CustomerResponse, CustomerErrors.NotFound>>
{
    public async Task<Result<CustomerResponse, CustomerErrors.NotFound>> HandleAsync(
        GetCustomerQuery query,
        CancellationToken cancellationToken) =>
        await customers.GetAsync(query.CustomerId, cancellationToken) is { } customer
            ? customer.ToResponse()
            : new CustomerErrors.NotFound(query.CustomerId);
}

// Banking.Module/BankingModule.cs
.AddScoped<
    IQueryHandler<GetCustomerQuery, Result<CustomerResponse, CustomerErrors.NotFound>>,
    GetCustomerHandler>()
```
- The caller injects `IQueryHandler<GetCustomerQuery, Result<CustomerResponse, CustomerErrors.NotFound>>`, never the handler class, and converts the answer to its own types in one small class (`CatalogPriceLists` in Ticketing).
- The owner becomes its own service → register an `IQueryHandler<…>` that calls it over HTTP; the caller does not change.
- Several rows at once: a query with the IDs (`GetTitlesQuery(PerformanceIds)`), never one call per row.

## Events
- Event = past tense (`AccountOpened`); command = imperative. Domain events stay in the module ([messaging.md](messaging.md)); integration events leave it.
- Jobs: [jobs.md](jobs.md). Delivery and retry rules: [reliability.md](reliability.md).

## Lookups
- Live in the module that owns the rule, reading other modules' contracts if needed; paged `QUERY` ([api.md](api.md)).
- Lookup and write operation share constants and the rule; the backend validates again on write.
