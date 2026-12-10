# ADR-0008: Generators before AI

Accepted · framework · 2026-12-07

## Decision
- Structure comes from generators: `dotnet new moderato-app|moderato-module|moderato-feature`, `turbo gen` for frontend.
- Skills run the generator, then AI writes domain logic test-driven. Without generator: follow the example and say so.
- Later: a deterministic outer harness calling Claude headless.

## Consequences
- Templates maintained per framework version; skills stay short.
