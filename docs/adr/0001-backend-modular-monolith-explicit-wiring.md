# ADR-0001: Modular monolith, explicit wiring

Accepted · backend · 2026-12-07

## Context
- Monoliths become one blob; microservices cost too much too early.
- Scanning or generated wiring hides adapters, defaults and lifetimes.

## Decision
- Modular monolith; each module owns its schema and migrations.
- Modules use only each other's `Application.Contracts`: data via sync calls, consequences via integration events.
- One folder per aggregate (amended #212: was one folder per use case), with `Events/`, `Errors/`, `EventHandlers/`, `Jobs/` subfolders.
- Projects: `Domain.Shared`, `Domain`, `Application.Contracts`, `Application`, `Infrastructure.Database`, `Infrastructure.<Integration>`, `Api`, `Module`.
- Module implements `IModule`; host registers it explicitly (core + edges, web and worker hosts: ADR-0044). No runtime scanning, no mediator; generated registration only at compile time through `AddReferencedModules()` (amended by ADR-0044, #131).
- Source generators only for translations and strongly typed IDs (ADR-0012).

## Rejected
|Alternative|Why|
|-|-|
|Layered monolith|Domains leak, no extraction path|
|Microservices first|Cost without need|
|Assembly scanning / generated DI|Opaque, slow, unclear lifetimes|
|MediatR|Solves nothing here|
|One folder per use case (until #212)|Folders of one or two files; events and errors flat next to the aggregate; jobs and event handlers hard to find|

## Consequences
- More, small projects (cacheable builds); architecture tests guard boundaries.
- Extracting a module: its host becomes the wiring, contracts go HTTP.
