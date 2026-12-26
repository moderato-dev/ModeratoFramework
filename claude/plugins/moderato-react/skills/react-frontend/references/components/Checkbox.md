# Checkbox

<!-- Generated from src/web/packages/ui-contracts/src/fields/Checkbox/Checkbox.contract.ts: node scripts/component-docs.mjs -->

Yes or no that is saved with the form, or one of several choices. Applies immediately: `Switch`; one of a few: `RadioGroup`. Several choices of one field: one `Checkbox` per choice, all with the `name` of the field; its error on the last one.

```tsx
import { Checkbox } from '@moderato-dev/ui-contracts/components';

<Checkbox name="terms" label="I accept the terms" isSelected={v} onChange={set} />

<Checkbox
  name="terms-invalid"
  label="I accept the terms"
  isSelected={v}
  onChange={set}
  isRequired
  error="Accept the terms to continue."
/>
```

## Behaviour

- Keyboard: Space checks and unchecks it.
- Accessibility: A native checkbox with a label and an `id` of its own, also when boxes share a `name`; description and error are linked with `aria-describedby`.
- Controlled: shows `isSelected`, a click calls `onChange` only.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`isSelected` (required)|`boolean`||Checked or not.|
|`isIndeterminate`|`boolean`|`false`|Some of the things below it are checked: shows a dash.|
|`name` (required)|`string`||Name in the form; the `ErrorSummary` finds the field by it.|
|`label` (required)|`string`||Text above or next to the field, always visible.|
|`description`|`string`||Help that stays visible below the field.|
|`error`|`string \| undefined`||Translated error below the field; sets `aria-invalid`.|
|`isRequired`|`boolean`|`false`|Marks the field as required; the form schema does the check.|
|`isDisabled`|`boolean`|`false`|Cannot be used now.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Events

|Name|Type|Default|What|
|-|-|-|-|
|`onChange` (required)|`(isSelected: boolean) => void`||The user checked or unchecked it; gets the new state.|
|`onBlur`|`() => void`||The user left the field: the moment to validate it.|
