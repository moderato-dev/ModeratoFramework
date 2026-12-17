# ADR-0030: Start-up validation is skipped during the build-time OpenAPI run

Accepted · backend · 2026-12-11

Amendment decided 2026-12-16: check native XML comments (#86)

## Context
- `dotnet build` starts the host (mock server) to write `openapi/<Host>.json`, without secrets or deployed settings. `ValidateOnStart` of a required secret or of `Moderato:Http:Clients:<name>:BaseAddress` broke the build.

## Decision
- `AddModeratoOpenApi` skips the start-up validation of options (`ValidateOnStart`) when `BuildTimeDocument.IsGenerating` (the entry assembly is `GetDocument.Insider`). Other start-up work (secret store, connections) checks `BuildTimeDocument.IsGenerating` itself or is lazy.
- A deployed host validates as before.

## Rejected
|Alternative|Why|
|-|-|
|Placeholder values in `appsettings.json`|Fake secrets and URLs in shipped configuration|
|Validate lazily on first use|Moves a start-up failure to the first request|

## Consequences
- A required setting is still required at a real start.
- Code that touches an external system at start-up must read `IsGenerating`.
