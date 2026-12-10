# Architecture

## Modules
- Split by business domain; module owns its schema (camelCase, e.g. `banking`) and migrations.
- Need data from another module → call its contract. Something happened others react to → integration event (documented in AsyncAPI).
- A module can later become a service: contracts → HTTP, events → broker.

## Projects per module
|Project|Contains|
|-|-|
|`<M>.Domain.Shared`|Constants, strongly typed IDs, domain errors|
|`<M>.Domain`|Aggregates, value objects, domain events, ports (repository/integration interfaces)|
|`<M>.Application.Contracts`|Requests, responses, integration events, public interface|
|`<M>.Application`|Handlers, `<Area>/<UseCase>/`|
|`<M>.Infrastructure.Database`|Repositories, storage model, migrations|
|`<M>.Infrastructure.<Integration>`|One adapter per integration|
|`<M>.Api`|Endpoints, `<Area>/<UseCase>/`|
|`<M>.Module`|`IModule` implementation|

Keep projects small (cacheable builds); a change should touch few projects.

## Wiring
- `IModule.Install(services, configuration)` (`Moderato.Modularity`), `IModuleWithEndpoints.MapEndpoints(app)` (`Moderato.AspNetCore.Endpoints`); host: `builder.AddModule<BankingModule>()`.
- Packages per project: `Moderato.Layer.*` (Domain, Contracts, Application, Api, Infrastructure.EfCore, Host, Testing) or their parts.
- Explicit extension methods; no scanning, no generated registration, no mediator. See [example-infrastructure.md](example-infrastructure.md).

## Handlers
- One per use case; only coordinates: convert input, load, call domain, save.
- No business logic, no generic services/managers. Reuse via value objects or small classes named after the rule.

## Events and commands
- Event = past tense (`RolePermissionsChanged`); command = imperative (`ClearPermissionCache`); an event may trigger a command.
- Domain events stay in the module (and tenant). Integration events leave it; infrastructure adds tenant, trace context, audit scope to the envelope.

## Outbox and jobs
- Outbox/messaging behind ports; tooling not chosen yet.
- Jobs via the Moderato job wrapper, adapter per hosting profile (Hangfire on App Service, triggers on Functions). Wrapper carries tenant, trace context, audit scope.

## Lookups
- Live in the module that owns the rule (author lookup for books → Books), reading other modules if needed.
- Lookup and write operation share constants; the backend validates again on write.
