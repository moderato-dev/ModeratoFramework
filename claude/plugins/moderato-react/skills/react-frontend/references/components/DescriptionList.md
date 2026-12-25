# DescriptionList

<!-- Generated from src/web/packages/ui-contracts/src/data/DescriptionList/DescriptionList.contract.ts: node scripts/component-docs.mjs -->

Facts about one thing as term and value: the read-only details of a record. Many records: `Table`.

```tsx
import { DescriptionList } from '@moderato-dev/ui-contracts/components';

<DescriptionList
  items={[
    { term: 'IBAN', description: 'BE68 5390 0754 7034' },
    { term: 'Holder', description: 'Ada Lovelace' },
    { term: 'Status', description: <Badge tone="success">open</Badge> },
  ]}
/>

<DescriptionList
  items={[{ term: 'Session', description: '01JGXQ7K4M9R2T5V8W1Y3Z6B0CDEFGHJKMNPQRSTVWXYZ' }]}
/>
```

## Behaviour

- Keyboard: None: not interactive.
- Accessibility: A native `<dl>`: a screen reader reads each value with its term.
- Shows the items in the given order.
- A long value without spaces, such as an ID, wraps.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`items` (required)|`readonly { term: string; description: ReactNode }[]`||The facts; each `term` is used once.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|
