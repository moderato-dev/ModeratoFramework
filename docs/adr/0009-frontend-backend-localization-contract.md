# ADR-0009: Localization contract, ICU

Accepted · frontend · 2026-12-07

## Decision
- JSON, flat keys, ICU MessageFormat; optional `@key` metadata (description, context, placeholder types), like ARB.
- Owner of the text defines the contract:
  - Backend (errors, enums): source generator derives keys + typed placeholders (an error's reason is an enum, translated with `select`); analyzer diagnostics `MODL001`-`MODL012` fail the build on a missing key, wrong placeholder, invalid ICU, unknown key in a translation, missing base file (MODL007, a missing translation, too, as warnings are errors).
  - Frontend-only: base file; `@moderato-dev/i18n` formats ICU with FormatJS (ADR-0045; vectors shared with the backend), i18next only loads namespaces (`parseInterpolation: false`); typed keys (`ResourceNamespaceMap` per package); Vite step emits typed ICU parameters; a locale validator for CI.
- Other languages validated in CI against the base file.
- Base language per project; default English (also shared modules).
- Baked into the build; optional external overlay at runtime.

## Consequences
- Accepted source generators: translations and strongly typed IDs (ADR-0012).
- Business terms as parameters are keys themselves; grammar via `select`.
