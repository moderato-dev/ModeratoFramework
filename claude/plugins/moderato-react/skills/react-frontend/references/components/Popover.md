# Popover

<!-- Generated from src/web/packages/ui-contracts/src/overlays/Popover/Popover.contract.ts: node scripts/component-docs.mjs -->

Extra information or a small panel behind a button, without blocking the page. A decision: `Dialog`; actions: `Menu`.

```tsx
import { Popover } from '@moderato-dev/ui-contracts/components';

<Popover trigger="What is an IBAN?">
  <Text>The international number of a bank account.</Text>
</Popover>
```

## Behaviour

- Keyboard: Enter or Space opens and closes it; Escape closes it.
- Accessibility: A button that tells whether the panel is open; the panel follows it in the tab order.
- Closes on a click outside. Keeps its own state: it cannot be opened from code.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`trigger` (required)|`ReactNode`||Text or content of the button.|
|`triggerLabel`|`string`||Accessible name of the button when `trigger` is not text.|
|`children` (required)|`ReactNode`||Content of the panel.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|
