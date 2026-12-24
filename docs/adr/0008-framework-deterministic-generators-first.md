# ADR-0008: Generators before AI

Accepted · framework · 2026-12-07

Amendment 2026-12-24 (owner, #462): tests stay required, test-first does not; "test-driven" below no longer sets an order. The rule: `dotnet-testing` skill, "When a test is needed".

## Decision
- Structure comes from generators: `dotnet new moderato-app|moderato-module|moderato-feature`, `turbo gen` for frontend.
- Skills run the generator, then AI writes domain logic test-driven. Without generator: follow the example and say so.
- Later: a deterministic outer harness calling Claude headless.

## Consequences
- Templates maintained per framework version; skills stay short.
