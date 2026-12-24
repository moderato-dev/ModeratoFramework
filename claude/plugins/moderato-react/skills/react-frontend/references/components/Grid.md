# Grid

<!-- Generated from src/web/packages/ui-contracts/src/layout/Grid/Grid.contract.ts: node scripts/component-docs.mjs -->

Equal columns, as many as fit: cards, tiles. One row or column: `Stack`; records: `Table`.

```tsx
import { Grid } from '@moderato-dev/ui-contracts/components';

<Grid minColumnWidth="sm" gap="lg">
  <Card title="Balance">
    <Text>€ 1,250.50</Text>
  </Card>
  <Card title="Limit">
    <Text>90% used today</Text>
  </Card>
  <Card title="Cards">
    <Text>2 active</Text>
  </Card>
</Grid>
```

## Behaviour

- Keyboard: None: not interactive.
- Accessibility: No role: screen readers follow the order of the children.
- On a narrow screen the columns wrap down to one; no breakpoints to set.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`children` (required)|`ReactNode`||The cells.|
|`minColumnWidth`|`'sm' \| 'md' \| 'lg'`|`'md'`|Narrowest width of a column before the row wraps.|
|`gap`|`Space`|`'md'`|Space between the cells.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Types

```ts
/** Space between things, from none to extra large. */
export type Space = 'none' | 'xs' | 'sm' | 'md' | 'lg' | 'xl';
```
