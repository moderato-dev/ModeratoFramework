# NumberField

<!-- Generated from src/web/packages/ui-contracts/src/fields/NumberField/NumberField.contract.ts: node scripts/component-docs.mjs -->

A number or an amount, written the way the user's language does (`1.234,5`). Digits that are no quantity (IBAN, postal code): `TextField`.

```tsx
import { NumberField } from '@moderato-dev/ui-contracts/components';

<NumberField
  name="amount"
  label="Amount"
  value={v}
  onChange={set}
  formatOptions={{ style: 'currency', currency: 'EUR' }}
  minValue={0}
/>

<NumberField
  name="limit"
  label="Daily limit"
  value={v}
  onChange={set}
  isRequired
  error="Enter a limit."
/>
```

## Behaviour

- Keyboard: Up and Down change the number by `step`; Home and End go to the limits.
- Accessibility: A labelled text input that brings up the number keyboard on a phone.
- Reads and formats the number when the user leaves the field; a number outside the limits stays as typed, the form schema refuses it.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`value` (required)|`number \| null`||The number, or `null` when empty.|
|`minValue`|`number`||Lowest number for the arrow keys; put the limit in the form schema too.|
|`maxValue`|`number`||Highest number for the arrow keys; put the limit in the form schema too.|
|`step`|`number`|`1`|How much an arrow key adds; a typed number may lie between two steps.|
|`formatOptions`|`Intl.NumberFormatOptions`||How the number is shown, e.g. `{ style: 'currency', currency: 'EUR' }`.|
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
|`onChange` (required)|`(value: number \| null) => void`||The user entered another number, or emptied the field (`null`).|
|`onBlur`|`() => void`||The user left the field: the moment to validate it.|
