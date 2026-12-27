# ADR-0053: Form validation with a hand-written Zod 4 mini schema per form

Accepted · frontend · 2026-12-21

## Context
- Frontend review (#285, item 18; #291): the shell's own `rules` (`required`, `maxLength`, `pattern`) were a small custom validation library; length limits were literals in JSX (`maxLength={128}`), repeated beside the rule.
- A form model does not match the API body (dates split into date + time, `null` until chosen, derived fields), so a schema generated from OpenAPI does not fit the form.
- TanStack Form takes any Standard Schema validator.

## Decision
- **Zod 4 mini** (`zod/mini`, tree-shakable functions): one schema per form, written by hand beside the form. No orval Zod output.
- **Messages** from the feature's `t`: the schema is a factory `(t) => z.object(…)`; no English in a schema.
- **Limits** are named constants beside the schema; `FormField` reads `isRequired` and `maxLength` from the field's schema, no literals in JSX.
- **Shell glue** (`@moderato-dev/shell`): `useSchemaForm`, `SchemaForm` and `FormField` (a field is a name and a label, checked by the compiler) on top of `schemaValidation(schema, { mode })` = the schema at form level (`onDynamic` + `revalidateLogic`: on leaving a field or on submit, then on every change); `FormErrorSummary` (the errors of the last submit) and `bindField` read Standard Schema issues; `bindField` shows only errors of fields left or after a submit attempt. `rules` is removed.
- **Server stays authoritative**: it still rejects; a failed save is one message above the form (ADR-0055).

## Rejected
|Alternative|Why|
|-|-|
|Keep `rules`|Own validation library to maintain; no cross-field checks, no typed output|
|Zod classic (`zod`)|Method chains are not tree-shaken: larger feature chunks|
|Schemas generated from OpenAPI (orval `zod`)|The form model is not the API body; still needs a hand-written layer|
|Valibot|Similar size; Zod is what most examples and AI training data use|
|Field-level validators per field|Cross-field checks need the other field; one schema per form is one place|

## Consequences
- Features depend on `zod` (peer + dev; the generator adds it); the shell has it as a dependency.
- Changing a limit = one constant; keep it equal to the backend's (the backend still rejects).
- Ticketing booking (buyer, discount code) and backoffice (hall, performance, discount code, refund) forms use a schema each.
