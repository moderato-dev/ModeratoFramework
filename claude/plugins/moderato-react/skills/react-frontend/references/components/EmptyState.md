# EmptyState

<!-- Generated from src/web/packages/ui-contracts/src/layout/EmptyState/EmptyState.contract.ts: node scripts/component-docs.mjs -->

Shown where a list or table would be when there is nothing yet, with the first step.

```tsx
import { EmptyState } from '@moderato-dev/ui-contracts/components';

<EmptyState
  title="No payments yet"
  description="Payments you make appear here."
  action={<Button variant="primary">New payment</Button>}
/>
```

## Behaviour

- Keyboard: None of its own; `action` is in the tab order.
- Accessibility: Plain text, no heading; not announced.
- Not for an error (`Alert`) and not while loading (`Spinner`).

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`title` (required)|`string`||What is missing, e.g. "No payments yet".|
|`description`|`string`||Why, or what will appear here.|
|`action`|`ReactNode`||The first step: a `Button` or `Link`.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|
