# ADR-0033: A host with zero modules is valid

Accepted · framework · 2026-12-11

Amendment decided 2026-12-16: the starter installs default modules (#88)

## Context
- The generated app starts without modules; `MapModules()` threw, so the first build, the convention tests and the template smoke needed a special case.

## Decision
- `MapModules()` without any `AddModule` maps nothing; the audit module still needs at least one audited module and joins the host with the first module (template: `AppModules.cs` audits the registered modules, none = no audit module).

## Rejected
|Alternative|Why|
|-|-|
|Throw when empty|Blocks the fresh app and tests of the host alone|

## Consequences
- A forgotten `AddModule` is not an error: the host's endpoint list (convention tests) catches it.
