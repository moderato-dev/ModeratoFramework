# Select

<!-- Generated from src/web/packages/ui-contracts/src/fields/Select/Select.contract.ts: node scripts/component-docs.mjs -->

Choose one of about five to fifteen options from a list that opens. Fewer: `RadioGroup`; a long list to search: `Combobox`.

```tsx
import { Select } from '@moderato-dev/ui-contracts/components';

<Select
  name="kind"
  label="Account type"
  placeholder="Choose a type"
  options={options}
  value={v}
  onChange={set}
/>

<Select
  name="kind-invalid"
  label="Account type"
  options={options}
  value={v}
  onChange={set}
  isRequired
  error="Choose an account type."
/>
```

## Behaviour

- Keyboard: Up and Down change the choice; typing jumps to an option; Space opens the list.
- Accessibility: A native `<select>` with a label.
- With a `placeholder` the user can go back to no choice (`null`); without one the empty option is gone once something is chosen.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`options` (required)|`readonly Option[]`||The options, in the order shown.|
|`value` (required)|`string \| null`||`value` of the chosen option, or `null` for none.|
|`placeholder`|`string`||Text of the empty first option.|
|`name` (required)|`string`||Name in the form; also used for the `id` and the link from the `ErrorSummary`.|
|`label` (required)|`string`||Text above or next to the field, always visible.|
|`description`|`string`||Help that stays visible below the field.|
|`error`|`string \| undefined`||Translated error below the field; sets `aria-invalid`.|
|`isRequired`|`boolean`|`false`|Marks the field as required; the form schema does the check.|
|`isDisabled`|`boolean`|`false`|Cannot be used now.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Events

|Name|Type|Default|What|
|-|-|-|-|
|`onChange` (required)|`(value: string \| null) => void`||The user chose an option, or the empty one (`null`).|
|`onBlur`|`() => void`||The user left the field: the moment to validate it.|

## Types

```ts
/** One choice of a `Select` or `RadioGroup`. */
export interface Option {
  /** Value given to `onChange`; unique, not empty. */
  value: string;
  /** Text the user sees. */
  label: string;
  /** Visible, but cannot be chosen. @defaultValue `false` */
  isDisabled?: boolean;
}
```
