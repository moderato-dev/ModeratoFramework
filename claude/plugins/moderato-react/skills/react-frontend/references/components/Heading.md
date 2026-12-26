# Heading

<!-- Generated from src/web/packages/ui-contracts/src/layout/Heading/Heading.contract.ts: node scripts/component-docs.mjs -->

Heading of a section. The title of the page: `PageHeader`; of a card: `title` of `Card`.

```tsx
import { Heading } from '@moderato-dev/ui-contracts/components';

<Heading level={1}>Heading 1</Heading>

<Heading level={2}>Heading 2</Heading>
```

## Behaviour

- Keyboard: None: not interactive.
- Accessibility: A native `<h1>` to `<h6>`: screen readers jump between them, so skip no level.
- The level decides the size.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`level` (required)|`HeadingLevel`||Level in the page; `1` is the page title.|
|`children` (required)|`ReactNode`||The text.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Types

```ts
/** Heading level: `1` is the page title. */
export type HeadingLevel = 1 | 2 | 3 | 4 | 5 | 6;
```
