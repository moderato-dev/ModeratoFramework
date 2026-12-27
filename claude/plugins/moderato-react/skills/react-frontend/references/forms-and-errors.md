# Forms and errors

## Forms (TanStack Form + Zod mini + shell helpers)
Source: `src/web/packages/shell/src/schema-form/`, `form.ts`, `form-problem.tsx`; tests: `src/web/packages/shell/test/schema-form.test.tsx`; ADR-0053, ADR-0055.

```tsx
// samples/Ticketing/src/web/features/booking/src/pages/OrderPage/BuyerForm.tsx
const checkout = useApiMutation(requestCheckoutMutation(orderId), { invalidates: [getOrderQuery(orderId).queryKey] });
const schema = useMemo(() => buyerSchema(t), [t]);
const form = useSchemaForm({
  schema,
  defaultValues: { buyerName: user.name, buyerEmail: user.email ?? '' },
  error: checkout.error,
  onSubmit: checkout.mutate, // gets the values as the schema returns them
});
<SchemaForm of={form} title={t('buyer.title')} problemsTitle={t('buyer.problems')}>
  <FormField of={form} as={TextField} name="buyerName" label={t('buyer.name')} autoComplete="name" testId="buyer-name" />
  <Button type="submit" isPending={checkout.isPending} testId="checkout">{t('buyer.submit')}</Button>
</SchemaForm>
```
- **A field is `<FormField of as name label …>`**: value, error (also the server's), required mark and maximum length come from the form and its schema. An unknown name, a component of another type of value or a missing label does not compile. `as` is a field contract or an own component with the props `name`, `value`, `onChange`, `onBlur`, `error`.
- `form.api` is the TanStack form: `form.api.reset()`, `.setFieldValue(…)`, `.handleSubmit()` (a button outside the form, in a dialog), `<form.api.Subscribe>`.
- A special field keeps the long form, `<form.api.Field name="roles" …>{(field) => <X {...bindField<T>(field, form.serverErrors)} />}</form.api.Field>`: rows, several checkboxes of one field, a listener, props that follow the value.
- Native attributes for accessibility (`required`, `maxLength`, `type`) stay on the fields; the browser's own validation display is off (`Form` renders `<form noValidate>`). Field messages come from the form schema: inline under the field (`aria-invalid`, `aria-describedby` on the input) and in the summary above the form, `problemsTitle` (the errors of the last submit; focused on a failed submit; each item links to its field). A form of one field needs none. Never a hand-written `<form.Subscribe>` around `ErrorSummary`: the errors arrive after `submissionAttempts` changes, so it misses the first submit.
- **One Zod 4 mini schema per form** (`import { z } from 'zod/mini'`), written by hand next to the form: the form model is not the API body (no generated schema). The backend stays authoritative; async validation (uniqueness) via backend helpers.
  - Factory `(t) => z.object({...})`, every check with a message from the feature's `t` (no English in a schema); `useMemo(() => xSchema(t), [t])`. Shared "too long" text: the feature key `form.tooLong` (`{max}`).
  - Lengths and patterns are named constants beside the schema (`codeMaxLength = 32`); no number literals in JSX, and no `pattern=` on the field (the form is `noValidate`: the schema's regex is the one check).
  - Required text: `z.string().check(z.trim(), z.minLength(1, t(…)))`. Required choice or date (`null` until set): `z.string(t(…)).check(z.minLength(1, t(…)))`; number: `z.number(t(…)).check(z.int(…), z.minimum(…), z.maximum(…))`.
  - `NumberField` keeps what the user types: `minValue`, `maxValue` and `step` only steer the arrow keys, the schema refuses the number with the field's message. Limits on the field without the same limits in the schema are no check.
  - Cross-field: `.check(z.refine((v) => …, { error: t(…), path: ['endTime'] }))` on the object (runs once the fields are valid).
  - A list of rows the user adds and removes: `<form.api.Field name="zones" mode="array">` with `pushValue`/`removeValue`, one component per row, fields named `zones[${index}].name`, test ids with the index. Schema: `z.array(rowSchema(t))`; a rule over the rows adds an issue at one field in `.check((ctx) => ctx.issues.push({ code: 'custom', message, path: [index, 'name'], input: ctx.value }))`. Example: Ticketing `HallsPage/CreateHallForm.tsx`.
  - A field is checked on leaving it, every field on submit, then on every change. A submit always checks the values of now: Enter in the last field saves and keeps the focus there; refused, the focus goes to the summary. `canSubmit` is therefore always true: use `canSave`. A field that is optional for the page (discount code: checked on apply only): `mode: 'submit'`, and `isRequired={false}` on the field.
  - `onSubmit` gets the trimmed, typed values (no `schema.parse`, no `?? ''`, no `.trim()`).
  - From the schema of the field: `isRequired` (it accepts no empty value) and `maxLength` (from `z.maxLength`); no literals in JSX.
- **A failed save is one message above the form**: `error: save.error` in `useSchemaForm`; `testId="venue"` on the `SchemaForm` names it `venue-problem`. Submit with `save.mutate(values, { onSuccess })`: no `try`/`catch`, no `useState` for a message, no fallback key per form; the next `mutate` clears it. `FormProblem` text: business → `messageKey` text, else `detail`; concurrency conflict (`concurrency.*`) → "changed meanwhile: reload"; 5xx/network → generic + `traceId`; a validation problem the schema missed → generic "not accepted" and the shell logs a `validation-mismatch` telemetry event (field names, no values): fix the schema. A non-form action (a button, row action, confirm dialog) shows `<FormProblem error={action.error} />` the same way (lint `moderato/shown-mutation-error`: every mutation's `error` is read; `mutateAsync` only with `.catch` or `await` in `try`/`catch`).
- **What the server says about a field also stands at that field** (name taken, current password wrong): from the same `error`. Works for a field check and a business rule (`fieldErrors`, ADR-0055); clears on the next save. The form's names are the request's in camelCase (`zones[1].name`); another name → only the message above the form. Removing a row also calls `save.reset()`: messages are by row number.
- Save is disabled while the form equals its original values or is submitting (`canSave`). Every edit form renders `<UnsavedChangesGuard form={form.api} />` (same test as `canSave`: differs from its original values, not submitting): leaving asks for confirmation (dialog for in-app navigation, the browser's prompt on tab close or reload); a search change on the same page is not leaving. With a guard, `mutate(values, { onSuccess })` runs after the submit ended: call `form.api.reset(values)` in `onSuccess` before navigating (also makes the saved values the new originals when the page stays).
- `canSave(form.api)` is not reactive in a component: wrap the button in `<form.api.Subscribe selector={(state) => state}>{() => <Button type="submit" isDisabled={!canSave(form.api)}>…</Button>}</form.api.Subscribe>`. A form whose defaults are already valid and prefilled (checkout with the user's name) is never "dirty": disable on `isPending` of the mutation only.
- A page-specific reaction to one problem (seats taken: refresh the map) goes in the mutation's `onError` and a check on `save.error` (`error.status === 409`), still no message state.
- A form inside a `Dialog` (refund, confirm): the form owns its submit; close the dialog from `onSuccess`, keep it open on a failure; `save.reset()` when it opens again. `zod` is a peer and dev dependency of the feature (the generator adds it).

|Helper|Does|
|-|-|
|`useSchemaForm({ schema, defaultValues, error, onSubmit, mode? })`|The form: `{ api, schema, error, serverErrors }`|
|`<SchemaForm of title problemsTitle? testId?>`|The form element: submit, the failed save, the list of wrong fields; its children below each other|
|`<FormField of as name label … />`|One field; other props go to the component and win over the schema's (`isRequired`, `maxLength`)|
|`useFieldErrors(save.error)`|Field name → the server's message for it, in the user's language (`messageKey`, else `detail`); empty without a failed save|
|`bindField<T>(field, serverErrors?)`|For a special field: `name`, `value`, `onChange`, `onBlur`, `error` (after blur or a submit attempt) for a field contract; with `serverErrors` also what the server says about it|
|`bindCheckbox(field, serverErrors?)`|The same for `Checkbox` / `Switch` (`isSelected`). Several choices of one field: one `Checkbox` per choice, all with `name={field.name}`, the error on the last|
|`<FormErrorSummary form={form.api} title={…} />`|What `problemsTitle` shows, for a form with its own `Form`: every wrong field of the last submit, in field order (test id `error-summary`); nothing before a submit|
|`<FileUploadField path={…} … />`|A file in a form: the value is the file ID, `''` while it is not ready or refused, `null` without a file ([shell.md](shell.md))|
|`<SettingsForm … />` · `<SettingField … />`|The form of a settings section · a field that says where its value comes from ([settings-screens.md](settings-screens.md))|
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
