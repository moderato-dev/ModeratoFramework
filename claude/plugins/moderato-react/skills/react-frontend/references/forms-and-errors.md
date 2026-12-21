# Forms and errors

## Forms (TanStack Form + Zod mini + shell helpers)
Source: `src/web/packages/shell/src/form.ts`; working example: `src/web/packages/shell/test/form.test.tsx`; ADR-0053.
- Native attributes for accessibility (`required`, `maxLength`, `type`) stay on the fields; the browser's own validation display is off (`Form` renders `<form noValidate>`). Messages come from the form schema and the server: inline under the field (`aria-invalid`, `aria-describedby` on the input) and in the `ErrorSummary` (focused on a failed submit; prop `focusOnChange`, default true; each item links to its field).
- **One Zod 4 mini schema per form** (`import { z } from 'zod/mini'`), written by hand next to the form: the form model is not the API body (no generated schema). The backend stays authoritative; async validation (uniqueness) via backend helpers.
  - Factory `(t) => z.object({...})`, every check with a message from the feature's `t` (no English in a schema); `useMemo(() => xSchema(t), [t])`. Shared "too long" text: the feature key `form.tooLong` (`{max}`).
  - Lengths and patterns are named constants beside the schema (`codeMaxLength = 32`); no number literals in JSX.
  - Required text: `z.string().check(z.trim(), z.minLength(1, t(…)))`. Required choice or date (`null` until set): `z.string(t(…)).check(z.minLength(1, t(…)))`; number: `z.number(t(…)).check(z.int(…), z.minimum(…), z.maximum(…))`.
  - Cross-field: `.check(z.refine((v) => …, { error: t(…), path: ['endTime'] }))` on the object (runs once the fields are valid).
  - `useForm({ defaultValues, ...schemaValidation(schema), onSubmit })`: a field is checked on leaving it, every field on submit, then on every change. A field that is optional for the page (discount code: checked on apply only): `schemaValidation(schema, { mode: 'submit' })`.
  - In `onSubmit`, `schema.parse(value)` gives the trimmed, typed values (no `?? ''`, no `.trim()`).
  - Field props from the schema: `{...fieldConstraints(schema.shape.name)}` → `isRequired` (accepts no empty value) and `maxLength` (from `z.maxLength`).
- A 400's `errors` land on the matching fields (`applyServerErrors`), shown until the user edits that field; the rest is returned for an alert or toast.
- Save is disabled while the form equals its original values or is submitting (`canSave`). Every edit form renders `<UnsavedChangesGuard form={form} />` (same test as `canSave`: differs from its original values, not submitting): leaving asks for confirmation (dialog for in-app navigation, the browser's prompt on tab close or reload); a search change on the same page is not leaving. Navigate after a save inside `onSubmit`: `await save.mutateAsync(value); await navigate(...)` (still submitting, so not blocked; `submitWithProblems` awaits too). `mutate(value, { onSuccess: () => navigate(...) })` runs after the submit ended and is blocked: call `form.reset(saved)` first, which also makes the saved values the new originals when the page stays.
- `canSave(form)` is not reactive in a component: wrap the button in `<form.Subscribe selector={(state) => state}>{() => <Button type="submit" isDisabled={!canSave(form)}>Save</Button>}</form.Subscribe>`. A form whose defaults are already valid and prefilled (checkout with the user's name) is never "dirty": disable on `isPending` of the mutation only.
- Business errors (409/422) are not field errors: `applyServerErrors` returns them as unmatched messages. Keep one `message` state per form: `if (unmatched.length > 0 || isBusinessProblem(error)) setMessage(problemText(error, t('<form>.failed')))` (both from `@moderato-dev/api`; one fallback key per form, never another form's), render `<Alert>` above the buttons and clear it on the next submit. `ApiProblem.isConcurrencyConflict` (code `concurrency.*`) is the one to answer with "changed meanwhile: reload and retry"; any other 409 is a state conflict and shows its `detail`. Write the `try`/`catch` once per app as a helper (`submitWithProblems(form, mutate, setMessage)`) instead of per form.
- A form inside a `Dialog` (refund, confirm): the form owns its submit; close the dialog from `onSuccess`, keep it open and show the alert on a business error. `@tanstack/react-form` and `zod` are peer and dev dependencies of the feature (the generator adds them).

```tsx
// src/web/packages/shell/test/form.test.tsx
const nameMaxLength = 64;
const renameSchema = z.object({ // in a feature: (t) => z.object(…) with t('…') messages
  name: z.string().check(z.trim(), z.minLength(1, 'Enter a name.'), z.maxLength(nameMaxLength, 'Too long.')),
  iban: z.string().check(z.regex(/^BE\d{2}/, 'Enter a Belgian IBAN.')),
});
const form = useForm({
  defaultValues: { name: 'Daily', iban: 'BE68' },
  ...schemaValidation(renameSchema),
  onSubmit: async ({ value, formApi }) => {
    try { await save(value); } catch (error) { onUnmatched(applyServerErrors(formApi, error)); }
  },
});
<Form aria-label="Rename" onSubmit={() => void form.handleSubmit()} summary={<ErrorSummary title="There is a problem" errors={errorSummaryOf(form)} />}>
  <form.Field name="name">
    {(field) => <TextField label="Name" {...fieldConstraints(renameSchema.shape.name)} {...bindField<string>(field)} />}
  </form.Field>
  <Button type="submit" isDisabled={!canSave(form)}>Save</Button>
</Form>
```
|Helper|Does|
|-|-|
|`bindField<T>(field)`|`name`, `value`, `onChange` (clears the server error), `onBlur`, `error` (after blur or a submit attempt) for a field contract|
|`bindCheckbox(field)`|The same for `Checkbox` / `Switch` (`isSelected`)|
|`schemaValidation(schema, { mode? })`|`useForm` options: the schema as Standard Schema validator (`onDynamic`, `revalidateLogic`): on leaving a field (`mode: 'submit'`: on submit), then on every change|
|`fieldConstraints(schema.shape.x)`|`isRequired`, `maxLength` for the field contract|
|`errorSummaryOf(form)`|The summary items, in field order: the errors shown on the fields (left or after a submit attempt)|
|`canSave(form)`|Not default values and not submitting|
|`applyServerErrors(form, error)`|Field errors of an `ApiProblem` (`validation`) onto fields on screen; returns the unmatched messages|

## Errors
- Error boundary per route (the router's `defaultErrorComponent` = `ProblemView` with retry) and a global one in the shell.
- API 404 on a page's data (loader or query): `ApiProblem.isNotFound` is also what TanStack Router recognises as `notFound()`, so the page shows `rootRoute.notFoundComponent` (the shell's not-found page) inside the layout; unknown URLs end there too (playground test: `shows an item the API does not know (404) as not found`).
- 4xx business errors: at the field or as a message, formatted in the frontend from `messageKey` + `parameters` (ADR-0009, ADR-0045); the backend's `detail` is only the fallback.
- 5xx and network: generic message + `traceId` (`Reference: …`), retry offered.
- 401: the shell navigates to login. 4xx from our own frontend are logged (they may reveal missing frontend checks).
