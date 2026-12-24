# RadioGroup

<!-- Generated from src/web/packages/ui-contracts/src/fields/RadioGroup/RadioGroup.contract.ts: node scripts/component-docs.mjs -->

Choose one of two to five options that are all visible. More options: `Select`.

```tsx
import { RadioGroup } from '@moderato-dev/ui-contracts/components';

<RadioGroup name="type" label="Account type" options={options} value={v} onChange={set} />

<RadioGroup
  name="type-h"
  label="Statement"
  orientation="horizontal"
  options={[
    { value: 'paper', label: 'Paper' },
    { value: 'digital', label: 'Digital' },
  ]}
  value={v}
  onChange={set}
  isRequired
  error="Choose a statement type."
/>
```

## Behaviour

- Keyboard: Tab enters the group at the chosen option; arrow keys choose another one.
- Accessibility: A `radiogroup` named by `label`, with native radios.
- Controlled. A chosen option cannot be cleared: add an option for "none".

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`options` (required)|`readonly Option[]`||The options, in the order shown.|
|`value` (required)|`string \| null`||`value` of the chosen option, or `null` for none yet.|
|`orientation`|`'horizontal' \| 'vertical'`|`'vertical'`|`horizontal` for two or three short options.|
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
|`onChange` (required)|`(value: string) => void`||The user chose another option; gets its `value`.|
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
