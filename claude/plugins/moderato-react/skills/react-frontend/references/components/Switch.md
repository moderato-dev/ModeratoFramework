# Switch

<!-- Generated from src/web/packages/ui-contracts/src/fields/Switch/Switch.contract.ts: node scripts/component-docs.mjs -->

Turns a setting on or off, immediately and without a save button. Saved with a form: `Checkbox`.

```tsx
import { Switch } from '@moderato-dev/ui-contracts/components';

<Switch
  name="notifications"
  label="Email notifications"
  description="Applies immediately."
  isSelected={v}
  onChange={set}
/>

<Switch
  name="disabled"
  label="Disabled"
  isSelected={false}
  onChange={() => undefined}
  isDisabled
/>
```

## Behaviour

- Keyboard: Space turns it on or off.
- Accessibility: A native checkbox with `role="switch"`: announced as on or off.
- Controlled: when saving the change fails, give back the old `isSelected` and show the error.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`isSelected` (required)|`boolean`||Checked or not.|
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
|`onChange` (required)|`(isSelected: boolean) => void`||The user checked or unchecked it; gets the new state.|
|`onBlur`|`() => void`||The user left the field: the moment to validate it.|
