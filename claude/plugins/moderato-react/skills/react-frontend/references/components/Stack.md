# Stack

<!-- Generated from src/web/packages/ui-contracts/src/layout/Stack/Stack.contract.ts: node scripts/component-docs.mjs -->

Puts things below or next to each other with equal space: the default for layout. Equal columns: `Grid`.

```tsx
import { Stack } from '@moderato-dev/ui-contracts/components';

<Stack gap="sm">
  <Text weight="bold">Daily account</Text>
  <Text tone="muted">BE68 5390 0754 7034</Text>
</Stack>

<Stack direction="row" align="center" justify="between" wrap>
  <Text>3 payments wait for you.</Text>
  <Button size="sm">Show them</Button>
</Stack>
```

## Behaviour

- Keyboard: None: not interactive.
- Accessibility: No role: screen readers follow the order of the children.
- Only the gap makes space: the children have no outer margin.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`children` (required)|`ReactNode`||The things to place.|
|`direction`|`'row' \| 'column'`|`'column'`|`row` next to each other, `column` below each other.|
|`gap`|`Space`|`'md'`|Space between the children.|
|`align`|`'start' \| 'center' \| 'end' \| 'stretch' \| 'baseline'`||Place across the direction, e.g. `center` for a button next to text.|
|`justify`|`'start' \| 'center' \| 'end' \| 'between'`||Place along the direction; `between` pushes the first and last child to the sides.|
|`wrap`|`boolean`|`false`|A row that does not fit continues on the next line.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Types

```ts
/** Space between things, from none to extra large. */
export type Space = 'none' | 'xs' | 'sm' | 'md' | 'lg' | 'xl';
```
