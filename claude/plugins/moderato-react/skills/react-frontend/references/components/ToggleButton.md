# ToggleButton

<!-- Generated from src/web/packages/ui-contracts/src/actions/ToggleButton/ToggleButton.contract.ts: node scripts/component-docs.mjs -->

A choice that stays pressed: a seat, bold text, a filter. An action: `Button`; a setting with its own label: `Switch`; yes or no in a form: `Checkbox`.

```tsx
import { ToggleButton } from '@moderato-dev/ui-contracts/components';

<ToggleButton isSelected={v} onChange={set}>
  Not pressed
</ToggleButton>

<ToggleButton isSelected={v} onChange={set}>
  Pressed
</ToggleButton>
```

## Behaviour

- Keyboard: Enter or Space presses it; in a `ToggleButtonGroup` the arrow keys move between the buttons.
- Accessibility: A native `<button>` with `aria-pressed`. Keep the same text in both states: the state is announced already.
- Controlled. Disabled: cannot get the focus.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`children` (required)|`ReactNode`||Text, or an icon with an `aria-label`.|
|`isSelected` (required)|`boolean`||The button is pressed.|
|`size`|`'sm' \| 'md'`|`'md'`|`sm` for many buttons close together.|
|`isDisabled`|`boolean`|`false`|Cannot be changed now; say why in the text or near the button.|
|`aria-label`|`string`||Accessible name; required when `children` is not text.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Events

|Name|Type|Default|What|
|-|-|-|-|
|`onChange` (required)|`(isSelected: boolean) => void`||The user pressed the button; gets the new state.|
