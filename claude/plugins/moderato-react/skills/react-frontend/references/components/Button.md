# Button

<!-- Generated from src/web/packages/ui-contracts/src/actions/Button/Button.contract.ts: node scripts/component-docs.mjs -->

Starts an action: save, open a dialog, submit a form. To go to another page: `Link`.

```tsx
import { Button } from '@moderato-dev/ui-contracts/components';

<Button type="submit" variant="primary">
  Save
</Button>

<Button variant="ghost" onPress={() => undefined}>
  Cancel
</Button>
```

## Behaviour

- Keyboard: Enter or Space presses it.
- Accessibility: A native `<button>`; an icon-only one needs `aria-label`. `aria-busy` announces a pending action.
- Pending: keeps the focus, ignores presses. Disabled: cannot get the focus.
- Takes the focus on the click, not on the press: a field that shows its error on blur moves nothing under the pointer.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`children` (required)|`ReactNode`||Text, or an icon with an `aria-label`.|
|`variant`|`'primary' \| 'secondary' \| 'danger' \| 'ghost'`|`'secondary'`|`primary`: the main action, one per page or dialog; `danger`: deletes or cannot be undone; `ghost`: least visible.|
|`size`|`'sm' \| 'md'`|`'md'`|`sm` for a button in a card, table row or alert.|
|`type`|`'button' \| 'submit' \| 'reset'`|`'button'`|`submit` for the button that submits its `Form`.|
|`isDisabled`|`boolean`|`false`|The action is not possible now; say why near the button.|
|`isPending`|`boolean`|`false`|The action runs: shows progress and ignores presses.|
|`aria-label`|`string`||Accessible name; required when `children` is not text.|
|`ref`|`Ref<HTMLButtonElement>`||The `<button>` element, for example to move the focus to it.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Events

|Name|Type|Default|What|
|-|-|-|-|
|`onPress`|`() => void`||The user pressed the button, by pointer or keyboard. Leave out for `type="submit"`: `Form` has `onSubmit`.|
