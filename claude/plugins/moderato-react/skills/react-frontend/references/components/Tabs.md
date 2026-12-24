# Tabs

<!-- Generated from src/web/packages/ui-contracts/src/navigation/Tabs/Tabs.contract.ts: node scripts/component-docs.mjs -->

Parts of one page of which the user sees one at a time. Other pages: `Link`.

```tsx
import { Tabs } from '@moderato-dev/ui-contracts/components';

<Tabs
  aria-label="Account"
  tabs={[
    { id: 'overview', label: 'Overview', content: <Text>Balance and recent activity.</Text> },
    { id: 'statements', label: 'Statements', content: <Text>Monthly statements.</Text> },
    {
      id: 'audit',
      label: 'Audit trail',
      content: <Text>Not available.</Text>,
      isDisabled: true,
    },
  ]}
/>
```

## Behaviour

- Keyboard: Left and Right choose the previous or next tab; Home and End the first or last; Tab goes to the content.
- Accessibility: A `tablist` named by `aria-label`; each panel is named by its tab.
- Only the chosen content is on the page. Without `selectedId` it starts at the first tab and keeps the choice itself.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`aria-label` (required)|`string`||Accessible name of the row of tabs.|
|`tabs` (required)|`readonly TabItem[]`||The tabs, in the order shown.|
|`selectedId`|`string`||`id` of the chosen tab: controlled, keep it in the URL.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Events

|Name|Type|Default|What|
|-|-|-|-|
|`onSelectionChange`|`(id: string) => void`||The user chose another tab; gets its `id`.|

## Types

```ts
/** One tab with its content. */
export interface TabItem {
  /** Unique in the tabs; `selectedId` refers to it. */
  id: string;
  /** Text on the tab. */
  label: string;
  /** Shown while the tab is chosen. */
  content: ReactNode;
  /** Visible, but cannot be chosen. @defaultValue `false` */
  isDisabled?: boolean;
}
```
