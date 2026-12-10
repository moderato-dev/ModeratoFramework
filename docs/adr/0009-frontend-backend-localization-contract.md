# ADR-0009: Localization contract, ICU

Accepted · frontend · 2026-12-07

## Decision
- JSON, flat keys, ICU MessageFormat; optional `@key` metadata (description, context, placeholder types), like ARB.
- Owner of the text defines the contract:
  - Backend (errors, enums): source generator derives keys + typed placeholders; special texts via `[LoggerMessage]`-style partial methods; analyzer fails build on missing key, wrong placeholder, invalid ICU.
  - Frontend-only: base file; i18next typed keys (`ResourceNamespaceMap` per package); Vite step emits typed ICU parameters (i18next can't, `parseInterpolation: false`).
- Other languages validated in CI against the base file.
- Base language per project; default English (also shared modules).
- Baked into the build; optional external overlay at runtime.

## Consequences
- Accepted source generators: translations and strongly typed IDs (ADR-0012).
- Business terms as parameters are keys themselves; grammar via `select`.
