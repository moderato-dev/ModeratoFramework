# Forms and errors

## Forms (TanStack Form + Zod mini + shell helpers)
Source: `src/web/packages/shell/src/form.ts`, `form-problem.tsx`; working examples: `src/web/packages/shell/test/form.test.tsx`, `form-problem.test.tsx`; ADR-0053, ADR-0055.
- Native attributes for accessibility (`required`, `maxLength`, `type`) stay on the fields; the browser's own validation display is off (`Form` renders `<form noValidate>`). Field messages come from the form schema: inline under the field (`aria-invalid`, `aria-describedby` on the input) and in the summary above the form, `<FormErrorSummary form={form} title={t(…)} />` (the errors of the last submit; focused on a failed submit; each item links to its field). Never a hand-written `<form.Subscribe>` around `ErrorSummary`: the errors arrive after `submissionAttempts` changes, so it misses the first submit.
- **One Zod 4 mini schema per form** (`import { z } from 'zod/mini'`), written by hand next to the form: the form model is not the API body (no generated schema). The backend stays authoritative; async validation (uniqueness) via backend helpers.
  - Factory `(t) => z.object({...})`, every check with a message from the feature's `t` (no English in a schema); `useMemo(() => xSchema(t), [t])`. Shared "too long" text: the feature key `form.tooLong` (`{max}`).
  - Lengths and patterns are named constants beside the schema (`codeMaxLength = 32`); no number literals in JSX, and no `pattern=` on the field (the form is `noValidate`: the schema's regex is the one check).
  - Required text: `z.string().check(z.trim(), z.minLength(1, t(…)))`. Required choice or date (`null` until set): `z.string(t(…)).check(z.minLength(1, t(…)))`; number: `z.number(t(…)).check(z.int(…), z.minimum(…), z.maximum(…))`.
  - `NumberField` keeps what the user types: `minValue`, `maxValue` and `step` only steer the arrow keys, the schema refuses the number with the field's message. Limits on the field without the same limits in the schema are no check.
  - Cross-field: `.check(z.refine((v) => …, { error: t(…), path: ['endTime'] }))` on the object (runs once the fields are valid).
  - A list of rows the user adds and removes: `<form.Field name="zones" mode="array">` with `pushValue`/`removeValue`, one component per row, fields named `zones[${index}].name`, test ids with the index. Schema: `z.array(rowSchema(t))`; a rule over the rows adds an issue at one field in `.check((ctx) => ctx.issues.push({ code: 'custom', message, path: [index, 'name'], input: ctx.value }))`. Example: Ticketing `HallsPage/CreateHallForm.tsx`.
  - `useForm({ defaultValues, ...schemaValidation(schema), onSubmit })`: a field is checked on leaving it, every field on submit, then on every change. A submit always checks the values of now: Enter in the last field saves and keeps the focus there; refused, the focus goes to the summary. `canSubmit` is therefore always true: use `canSave`. A field that is optional for the page (discount code: checked on apply only): `schemaValidation(schema, { mode: 'submit' })`.
  - In `onSubmit`, `schema.parse(value)` gives the trimmed, typed values (no `?? ''`, no `.trim()`).
  - Field props from the schema: `{...fieldConstraints(schema.shape.name)}` → `isRequired` (accepts no empty value) and `maxLength` (from `z.maxLength`).
- **A failed save is one message above the form**: `summary={<FormProblem error={save.error} />}` (with a `FormErrorSummary`: both in the `summary`). Submit with `save.mutate(schema.parse(value), { onSuccess })`: no `try`/`catch`, no `useState` for a message, no fallback key per form; the next `mutate` clears it. `FormProblem` text: business → `messageKey` text, else `detail`; concurrency conflict (`concurrency.*`) → "changed meanwhile: reload"; 5xx/network → generic + `traceId`; a validation problem the schema missed → generic "not accepted" and the shell logs a `validation-mismatch` telemetry event (field names, no values): fix the schema. A non-form action (a button, row action, confirm dialog) shows `<FormProblem error={action.error} />` the same way (lint `moderato/shown-mutation-error`: every mutation's `error` is read; `mutateAsync` only with `.catch` or `await` in `try`/`catch`).
- **What the server says about a field also stands at that field** (name taken, current password wrong): `const serverErrors = useFieldErrors(save.error)` once per form, `bindField(field, serverErrors)` on every field (rows: pass `serverErrors` on). Works for a field check and a business rule (`fieldErrors`, ADR-0055); clears on the next save. The form's names are the request's in camelCase (`zones[1].name`); another name → only the message above the form. Removing a row also calls `save.reset()`: messages are by row number.
- Save is disabled while the form equals its original values or is submitting (`canSave`). Every edit form renders `<UnsavedChangesGuard form={form} />` (same test as `canSave`: differs from its original values, not submitting): leaving asks for confirmation (dialog for in-app navigation, the browser's prompt on tab close or reload); a search change on the same page is not leaving. With a guard, `mutate(value, { onSuccess })` runs after the submit ended: call `formApi.reset(value)` in `onSuccess` before navigating (also makes the saved values the new originals when the page stays).
- `canSave(form)` is not reactive in a component: wrap the button in `<form.Subscribe selector={(state) => state}>{() => <Button type="submit" isDisabled={!canSave(form)}>Save</Button>}</form.Subscribe>`. A form whose defaults are already valid and prefilled (checkout with the user's name) is never "dirty": disable on `isPending` of the mutation only.
- A page-specific reaction to one problem (seats taken: refresh the map) goes in the mutation's `onError` and a check on `save.error` (`error.status === 409`), still no message state.
- A form inside a `Dialog` (refund, confirm): the form owns its submit; close the dialog from `onSuccess`, keep it open with `<FormProblem error={save.error} />` on a failure; `save.reset()` when it opens again. `@tanstack/react-form` and `zod` are peer and dev dependencies of the feature (the generator adds them).

```tsx
// src/web/packages/shell/test/form.test.tsx
const nameMaxLength = 64;
const renameSchema = z.object({ // in a feature: (t) => z.object(…) with t('…') messages
  name: z.string().check(z.trim(), z.minLength(1, 'Enter a name.'), z.maxLength(nameMaxLength, 'Too long.')),
  iban: z.string().check(z.regex(/^BE\d{2}/, 'Enter a Belgian IBAN.')),
});
const serverErrors = useFieldErrors(rename.error);
const form = useForm({
  defaultValues: { name: 'Daily', iban: 'BE68' },
  ...schemaValidation(renameSchema),
  onSubmit: ({ value }) => { rename.mutate(renameSchema.parse(value)); }, // rename = useApiMutation(…)
});
<Form aria-label="Rename" onSubmit={() => void form.handleSubmit()} summary={<><FormProblem error={rename.error} /><FormErrorSummary form={form} title="There is a problem" /></>}>
  <form.Field name="name">
    {(field) => <TextField label="Name" {...fieldConstraints(renameSchema.shape.name)} {...bindField<string>(field, serverErrors)} />}
  </form.Field>
  <Button type="submit" isDisabled={!canSave(form)}>Save</Button>
</Form>
```
|Helper|Does|
|-|-|
|`useFieldErrors(save.error)`|Field name → the server's message for it, in the user's language (`messageKey`, else `detail`); empty without a failed save|
|`bindField<T>(field, serverErrors?)`|`name`, `value`, `onChange`, `onBlur`, `error` (after blur or a submit attempt) for a field contract; with `serverErrors` also what the server says about it|
|`bindCheckbox(field, serverErrors?)`|The same for `Checkbox` / `Switch` (`isSelected`). Several choices of one field: one `Checkbox` per choice, all with `name={field.name}`, the error on the last|
|`schemaValidation(schema, { mode? })`|`useForm` options: the schema as Standard Schema validator (`onDynamic`, `revalidateLogic`): on leaving a field (`mode: 'submit'`: on submit), then on every change|
|`fieldConstraints(schema.shape.x)`|`isRequired`, `maxLength` for the field contract|
|`<FormErrorSummary form={form} title={…} />`|Every wrong field of the last submit, in field order (test id `error-summary`); nothing before a submit|
|`<FileUploadField path={…} … />`|A file in a form: the value is the file ID, `''` while it is not ready or refused, `null` without a file ([shell.md](shell.md))|
|`<SecretSettingField isSet={…} … />` · `useSettingField()`|A write-only secret · where a setting comes from ([settings-screens.md](settings-screens.md))|
|`canSave(form)`|Not default values and not submitting|
|`<FormProblem error={save.error} />`|The failed save as one message (`Alert`, `live="assertive"`, `traceId` reference); scrolls into view on each new failure, so a button far below it needs nothing extra; nothing without an error|

## Errors
- Error boundary per route, inside the layout (the router's `defaultErrorComponent` = `ProblemView`; its retry loads the page's data again, and coming back to a failed page asks the API again), and a global one in the shell.
- API 404 on a page's data (loader or query): `ApiProblem.isNotFound` is also what TanStack Router recognises as `notFound()`, so the page shows `rootRoute.notFoundComponent` (the shell's not-found page) inside the layout; unknown URLs end there too (`src/web/packages/shell/test/page-errors.test.tsx`).
- A query that fails without data goes to that boundary too, `useQuery` included (default of `createShellQueryClient`): never an empty list for a failed one. A query the page can do without: `throwOnError: false` (Ticketing `PaymentStatus`). A 401 waits for the session-expired dialog.
- 4xx business errors: one message above the form (`FormProblem`), formatted in the frontend from `messageKey` + `parameters` (ADR-0009, ADR-0045); the backend's `detail` is only the fallback.
- 5xx and network: generic message + `traceId` (`Reference: …`), retry offered.
- 429: "Too many requests. Wait 42 seconds and try again." from `Retry-After`, in `FormProblem` and `ProblemView`; no automatic retry.
- 401: the shell navigates to login. 4xx from our own frontend are logged (they may reveal missing frontend checks).
