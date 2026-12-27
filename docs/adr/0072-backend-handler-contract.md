# ADR-0072: One fixed contract for use-case handlers

Accepted · backend · 2026-12-27

## Context
- Handlers had a shape by habit: `HandleAsync` with any parameters, sometimes a second public method (#545).
- So a module that let others read its data wrote an interface per caller.

## Decision
- `Moderato.Contracts` has `IQuery<TResult>`, `IQueryHandler<TQuery, TResult>` and `ICommandHandler<TCommand, TResult>`. Every use-case handler implements one: one input, one answer, a `CancellationToken`.
- The input of a command: the request itself, or a `<UseCase>Command` record that adds the ID and the expected version (`RenameAccountCommand(AccountId, Request, ExpectedVersion)`). The input of a query: a record that implements `IQuery<TResult>`.
- The record stands above its handler in `Application`; a query that comes in over HTTP or that another module may ask is in `Application.Contracts`.
- PATCH is two use cases: a query that reads the patch model, a command that writes it.
- No mediator (ADR-0001 stands): endpoints, jobs and event handlers inject the handler class; registration stays `AddScoped<XHandler>()`.
- `HandlersImplementTheContract()` checks it: every `*Handler` in `Application` implements the contract and has no other public method. It replaces `HandlersTakeCancellationToken()`.

**Between modules** (#550)
- A module asks another module's query: it injects `IQueryHandler<TQuery, TResult>`; no interface per caller. The owner registers its handler under that interface.
- The owner becomes its own service: an HTTP version of the same handler is registered instead.

**Folders of the contracts** (#546)
- Per aggregate: `Events/`, `Queries/`, `Requests/`, `Responses/`; namespace = folder. Part of one kind → beside it (a sort column in `Queries/`); used by two kinds → the aggregate folder.
- A framework module has the four folders at the root of its `.Contracts` package; its errors, permissions and service interfaces stay at the root.
- A convention of the skill and the template, no analyzer. The wire name of an event does not depend on its namespace.

**Exceptions**
|What|Why|
|-|-|
|`AuthorizationHandler<,>`|Contract of ASP.NET Core|
|`IDomainEventHandler<T>`, `IIntegrationEventHandler<T>`|Contracts of their own (ADR-0019)|
|Services of framework modules with several operations (`ManageLogins`, `EditUser`, `ReadUsers`)|Internal, not named `*Handler`, grouped by shared rules; a framework use case with one `HandleAsync` does implement the contract|

## Rejected
|Alternative|Why|
|-|-|
|A mediator|Hides who calls what; ADR-0001|
|One interface for reads and writes|A reader does not see that the call changes something|
|Always an own command record, also around a single request|A second name for the same data|
|Inject the interface in the own endpoint|Longer, nothing gained inside one module|

## Consequences
- A record per use case with an ID; tests call the handler with it.
- The compiler ties a query to its answer.
