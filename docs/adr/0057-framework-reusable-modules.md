# ADR-0057: Reusable modules: lockstep version, in the framework repo, extension model partly open

Proposed · framework · 2026-12-21

## Context
- #101: modules (Banking-style bounded contexts) reused across apps. Owner input 2026-12-17: versioning and location decided; extension model deliberately kept open.
- Real needs settled: options, replaceable services, events, extra fields, dynamic forms. UI slot overrides also wanted.

## Decision
- **Versioning**: a reusable module is versioned lockstep with the framework (ADR-0007). Own version only once a team splits off.
- **Location**: in the framework repo for now. A separate modules monorepo is possible later.
- **Extension model, settled**:
  - Options plus replaceable services (registrations the app overrides).
  - Events as extension points (ADR-0019).
  - Extra fields per tenant or app.
  - Dynamic forms.
- **Wanted, not yet designed**: UI slot overrides.

## Open
- Mechanism for extra fields (storage, validation, API shape, typing).
- Dynamic forms: schema format, relation to Zod and the Form contract.
- UI slot overrides: slot contract, how an app replaces one.
- Trigger and process for splitting a module to its own version or repo.
- Extension model overall: decide after more worked cases; no industry pattern is adopted yet.

## Consequences
- No new packaging work now: modules stay in `src/` and follow ADR-0007.
- Each new module case is recorded on #101 to feed the open decisions; a follow-up ADR settles them.
