# Definition of Done

|Item|Verified by|
|-|-|
|Ticket, Conventional Commits, branch name|Hooks + PR check|
|Good tests (`dotnet-testing`: when a test is needed), behavioural test names|Check flags code without test changes; rest by review, not by commit order|
|Code layout: guards, blank lines between load · act · save, primary constructors, `Match`, 120 columns|IDE2001, MOD0108, MOD0901, MOD0902, MOD0903 (build); grouping: review|
|`CancellationToken` everywhere|CA2016 + convention test|
|Lists paged|Convention test|
|OpenAPI complete with examples|Convention test + contract check|
|Integration events in AsyncAPI|Convention rule exists; no AsyncAPI generator yet: review|
|Error codes documented + translated|Analyzer + convention test|
|All texts translated|Analyzer (backend), CI check (frontend)|
|Edit forms guard unsaved changes (`<UnsavedChangesGuard form={form} />`)|Review|
|Forms validate with one Zod mini schema per form (`useSchemaForm`), messages from `t`; fields are `FormField`, which takes `isRequired`/`maxLength` from the schema, no length literals or `pattern=` in JSX|Review|
|No value copied between features or from the backend; lists filtered by the API, not in the browser|Review|
|A failed save is one message above the form and at the field it names (`error: save.error` of `useSchemaForm`, `save.mutate`, no `try`/`catch`, no message `useState`); an endpoint names the field of a rule about one field (ADR-0055)|Review|
|Frontend files ≤ 150 lines, one component per file|ESLint `max-lines`, `moderato/one-component`|
|Tests select by test id, never by translated text|ESLint `moderato/test-id-query`|
|UI component: contract with TSDoc, a story per state, axe + keyboard tests in jsdom, axe + approved screenshot in Chromium, light and dark (done bar, ADR-0060)|`stories.test.tsx`, CI job `stories`; a new image: review|
|Every failing action shows its server error; no unhandled `mutateAsync` rejection|ESLint `moderato/shown-mutation-error`|
|Audit / personal-data config|MOD0803 (command handler), `EveryAggregateHasAuditConfiguration` (aggregate) + review (content)|
|Key flows in the trace|Review|
|ADR for architectural choice|Review (architecture is outside the whitelist anyway)|
|Docs updated in their one home, same PR (ADR-0014)|`docs-check.mjs` (links, sizes, index) + review|
|PR title conventional, readable as changelog line|PR title check|
|A patch on `hotfix/*` breaks nothing: only fixes and patch updates (ADR-0046)|Review|
|Breaking change has an upgrade guide (+ code fix where possible)|Review|
|General feedback captured|Human + review|
