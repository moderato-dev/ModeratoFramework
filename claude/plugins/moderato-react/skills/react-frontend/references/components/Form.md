# Form

<!-- Generated from src/web/packages/ui-contracts/src/form/Form/Form.contract.ts: node scripts/component-docs.mjs -->

Groups fields with one submit button, with the space between them.

```tsx
import { Form } from '@moderato-dev/ui-contracts/components';

<Form
  aria-label="Open account"
  onSubmit={validate}
  summary={
    <ErrorSummary
      title="There is a problem"
      errors={Object.entries(errors).map(([n, message]) => ({ name: n, message }))}
      focusOnChange={false}
    />
  }
>
  <TextField
    name="name"
    label="Account name"
    value={name}
    onChange={setName}
    isRequired
    error={errors['name']}
  />
  <TextField
    name="iban"
    label="IBAN"
    value={iban}
    onChange={setIban}
    isRequired
    error={errors['iban']}
  />
  <Stack direction="row">
    <Button type="submit" variant="primary">
      Open account
    </Button>
  </Stack>
</Form>
```

## Behaviour

- Keyboard: Enter in a one-line field submits.
- Accessibility: A native `<form>`; with `aria-label` screen readers list it as a form.
- Never reloads the page and shows no messages of the browser: validate in `onSubmit`.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`children` (required)|`ReactNode`||The fields and a `Button` with `type="submit"`.|
|`aria-label`|`string`||Accessible name of the form.|
|`summary`|`ReactNode`||Shown above the fields: the `ErrorSummary`.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Events

|Name|Type|Default|What|
|-|-|-|-|
|`onSubmit` (required)|`() => void`||The user submitted the form, with the button or Enter: validate, then save.|
