# TextField

<!-- Generated from src/web/packages/ui-contracts/src/fields/TextField/TextField.contract.ts: node scripts/component-docs.mjs -->

Text on one line, or on more lines with `rows`. A number: `NumberField`; a date: `DateField`.

```tsx
import { TextField } from '@moderato-dev/ui-contracts/components';

<TextField name="empty" label="Account name" value={v} onChange={set} />

<TextField
  name="described"
  label="Account name"
  description="Shown on statements."
  value={v}
  onChange={set}
  isRequired
/>
```

## Behaviour

- Keyboard: Enter submits the form; with `rows` it starts a new line.
- Accessibility: A native `<input>` or `<textarea>` with a label; description and error are linked with `aria-describedby`.
- Calls `onChange` at every key. The browser shows no messages of its own: the form schema validates.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`value` (required)|`string`||The text; empty is `''`.|
|`type`|`'text' \| 'email' \| 'tel' \| 'url' \| 'password' \| 'search'`|`'text'`|Kind of text: decides the phone keyboard and what the browser fills in.|
|`minLength`|`number`||Fewest characters; the form schema refuses less.|
|`maxLength`|`number`||Most characters; typing stops there.|
|`pattern`|`string`||Regular expression of the allowed text, one line only; the form schema refuses the rest.|
|`autoComplete`|`string`||What the browser may fill in, e.g. `email` or `new-password` (HTML `autocomplete`).|
|`placeholder`|`string`||Example of the text; never the label or needed help, it goes away while typing.|
|`rows`|`number`||Shows a field of this many lines.|
|`inputMode`|`'text' \| 'numeric' \| 'decimal' \| 'email' \| 'tel' \| 'url' \| 'search' \| 'none'`||Phone keyboard when it differs from `type`, e.g. `numeric` for a code.|
|`name` (required)|`string`||Name in the form; also used for the `id` and the link from the `ErrorSummary`.|
|`label` (required)|`string`||Text above or next to the field, always visible.|
|`description`|`string`||Help that stays visible below the field.|
|`error`|`string \| undefined`||Translated error below the field; sets `aria-invalid`.|
|`isRequired`|`boolean`|`false`|Marks the field as required; the form schema does the check.|
|`isDisabled`|`boolean`|`false`|Cannot be used now.|
|`isReadOnly`|`boolean`|`false`|Shows a value that can be read and copied, not changed.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Events

|Name|Type|Default|What|
|-|-|-|-|
|`onChange` (required)|`(value: string) => void`||The text changed; gets the whole text.|
|`onBlur`|`() => void`||The user left the field: the moment to validate it.|
