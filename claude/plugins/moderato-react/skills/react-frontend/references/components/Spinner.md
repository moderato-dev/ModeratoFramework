# Spinner

<!-- Generated from src/web/packages/ui-contracts/src/feedback/Spinner/Spinner.contract.ts: node scripts/component-docs.mjs -->

A short wait of unknown length: content that loads. A task with known progress: `Progress`; a running action: `Button` with `isPending`.

```tsx
import { Spinner } from '@moderato-dev/ui-contracts/components';

<Spinner label="Loading accounts" size="sm" />

<Spinner label="Loading accounts" />
```

## Behaviour

- Keyboard: None: not interactive.
- Accessibility: `role="status"`: `label` is announced, not shown.
- Turns until the caller removes it.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`label` (required)|`string`||What is loading; read out by screen readers.|
|`size`|`'sm' \| 'md' \| 'lg'`|`'md'`|`sm` in text, `lg` for a whole page.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|
