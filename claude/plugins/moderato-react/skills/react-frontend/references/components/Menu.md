# Menu

<!-- Generated from src/web/packages/ui-contracts/src/overlays/Menu/Menu.contract.ts: node scripts/component-docs.mjs -->

A button that opens a list of actions, for example per record. To choose a value: `Select`.

```tsx
import { Menu } from '@moderato-dev/ui-contracts/components';

<Menu
  label="Actions"
  onAction={fn()}
  items={[
    { id: 'rename', label: 'Rename' },
    { id: 'export', label: 'Export statements', isDisabled: true },
    { id: 'close', label: 'Close account', tone: 'danger' },
  ]}
/>
```

## Behaviour

- Keyboard: Enter, Space or Down opens it; arrow keys and typing move to an action; Enter runs it; Escape closes it.
- Accessibility: A button with a popup and a `menu`; the focus returns to the button.
- Closes after an action.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`label` (required)|`string`||Text of the button.|
|`items` (required)|`readonly MenuItem[]`||The actions, in the order shown.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Events

|Name|Type|Default|What|
|-|-|-|-|
|`onAction` (required)|`(id: string) => void`||The user chose an action; gets its `id`.|

## Types

```ts
/** One action in the menu. */
export interface MenuItem {
  /** Unique in the menu; given to `onAction`. */
  id: string;
  /** Text of the action. */
  label: string;
  /** Visible, but cannot be chosen. @defaultValue `false` */
  isDisabled?: boolean;
  /** `danger` for an action that deletes. @defaultValue `'neutral'` */
  tone?: 'neutral' | 'danger';
}
```
