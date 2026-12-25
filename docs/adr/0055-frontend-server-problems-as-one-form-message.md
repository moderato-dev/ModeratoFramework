# ADR-0055: A failed save is one message above the form; uncaught server validation is logged

Accepted · frontend · 2026-12-21

## Context
- Frontend review (#285, item 16; #289): every form copied the same `catch` (`applyServerErrors`, `if (unmatched.length > 0 || isBusinessProblem(error)) setFailure(problemText(…))`) plus a `useState` for the message: 5 pages and the order page.
- Client validation is the form's Zod mini schema (ADR-0053). A server validation problem the schema did not catch is a client/server mismatch, not something the user can fix at a field.
- TanStack Query already keeps the failed save in `mutation.error`; its mutation cache reports every failure in one place.
- A form-level error in TanStack Form's error map counts as invalid: the form refuses the next submit until it is cleared, so a retry after a network error would need extra clearing code per form.

## Decision
- **Message**: `<FormProblem error={save.error} />` from `@moderato-dev/shell`, in the `Form` `summary` (above the fields) or in a `Dialog`; renders nothing without an error; each new failure scrolls it into view, the focus stays on the button (#481). Text = `describeError`: business problem → `messageKey` text, else `detail`; concurrency conflict (`concurrency.*`) → shell `error.conflict` (reload); validation → `messageKey` text, else the generic shell `error.invalid`; 5xx/network → generic + `traceId`.
- **Submit**: `onSubmit: ({ value, formApi }) => save.mutate(schema.parse(value), { onSuccess: … })`. No `try`/`catch`, no message state; the next `mutate` clears the error. TanStack Form keeps field errors (schema) only.
- **No field mapping** of server validation, except what only the server can check (amended 2026-12-25, #238): `bindField(field, save.error)` shows its reason at the field, next to the message above the form; no state, so the next `mutate` clears it.
- **Telemetry**: `ShellProvider` subscribes to the query client's mutation cache; a failed mutation with a validation problem → `validation-mismatch` event (field names and `traceId`, never values) on the shell's telemetry sink.
- Removed: `applyServerErrors` (shell), `problemText`, `isBusinessProblem` (api).

## Rejected
|Alternative|Why|
|-|-|
|Server message in TanStack Form's error map (`setErrorMap`)|A form-level error blocks the next submit until cleared: retry after a network error needs clearing code per form|
|A `submitWithProblems(form, mutate, setMessage)` helper|A wrapper per call around what TanStack Query already holds (`mutation.error`)|
|Map server validation onto fields|The schema should have caught it: a mismatch to fix in code, logged instead|
|`MutationCache({ onError })` in `createShellQueryClient`|The query client is created before the telemetry sink exists; a subscription in `ShellProvider` sees both|

## Consequences
- Actions outside a form follow the same rule; lint `moderato/shown-mutation-error` (`@moderato-dev/eslint-config`) fails on a mutation whose `error` is never read and on an uncaught `mutateAsync` (#388).
- A form shows at most one server message, above the fields; field messages come from the schema, or for a field that opts in from the server.
- A mismatch shows up in telemetry with its field names: align the schema with the backend.
- Breaking for apps on the preview packages: replace `applyServerErrors`/`problemText`/`isBusinessProblem` with `FormProblem` + `mutate`.
