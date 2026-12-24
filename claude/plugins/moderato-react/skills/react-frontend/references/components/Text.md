# Text

<!-- Generated from src/web/packages/ui-contracts/src/layout/Text/Text.contract.ts: node scripts/component-docs.mjs -->

A paragraph. A title: `Heading`; a message that needs attention: `Alert`.

```tsx
import { Text } from '@moderato-dev/ui-contracts/components';

<Text>Default text</Text>

<Text tone="muted" size="sm">
  Muted small text
</Text>
```

## Behaviour

- Keyboard: None: not interactive.
- Accessibility: A native `<p>`; the words carry the meaning, not only the colour.
- Long text wraps.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`children` (required)|`ReactNode`||The text; may contain a `Link`.|
|`tone`|`'default' \| 'muted' \| Exclude<Tone, 'neutral' \| 'info'>`|`'default'`|Meaning and colour; `muted` for less important text.|
|`size`|`'sm' \| 'md' \| 'lg'`|`'md'`|Size of the letters.|
|`weight`|`'regular' \| 'bold'`|`'regular'`|`bold` for a value that matters most.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Types

```ts
/** Meaning of a message or status; the adapter gives it a colour. */
export type Tone = 'neutral' | 'info' | 'success' | 'warning' | 'danger';
```
