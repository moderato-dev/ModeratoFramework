# Badge

<!-- Generated from src/web/packages/ui-contracts/src/feedback/Badge/Badge.contract.ts: node scripts/component-docs.mjs -->

A short category or label next to a name or in a table cell. The status of a record: `StatusBadge`; a message: `Alert`.

```tsx
import { Badge } from '@moderato-dev/ui-contracts/components';

<Badge>neutral</Badge>

<Badge tone="info">info</Badge>
```

## Behaviour

- Keyboard: None: not interactive.
- Accessibility: Plain text; the text carries the meaning, the colour only supports it.
- A change is not announced.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`tone`|`Tone`|`'neutral'`|Meaning and colour.|
|`children` (required)|`ReactNode`||One or two words.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Types

```ts
/** Meaning of a message or status; the adapter gives it a colour. */
export type Tone = 'neutral' | 'info' | 'success' | 'warning' | 'danger';
```
