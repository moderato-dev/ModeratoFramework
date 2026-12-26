# Card

<!-- Generated from src/web/packages/ui-contracts/src/layout/Card/Card.contract.ts: node scripts/component-docs.mjs -->

A framed block of content that belongs together, for example in a `Grid`.

```tsx
import { Card } from '@moderato-dev/ui-contracts/components';

<Card title="Balance" actions={<Button size="sm">Details</Button>}>
  <Text size="lg" weight="bold">
    € 1,250.50
  </Text>
</Card>

<Card>
  <Text tone="muted">A card without a title is not a landmark.</Text>
</Card>
```

## Behaviour

- Keyboard: None of its own; the content is in the tab order.
- Accessibility: With a `title` a named region with a heading; without one a plain block.
- The card itself cannot be clicked: put a `Link` or `Button` in it.
- A long word in the title wraps.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`title`|`string`||Heading of the card.|
|`headingLevel`|`CardHeadingLevel`|`2`|Level of the heading: one below the heading above the card.|
|`children` (required)|`ReactNode`||The content.|
|`actions`|`ReactNode`||Buttons or links next to the title.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Types

```ts
/** Heading levels a card can use. */
export type CardHeadingLevel = 2 | 3 | 4;
```
