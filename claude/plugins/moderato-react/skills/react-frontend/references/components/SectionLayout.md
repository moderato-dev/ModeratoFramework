# SectionLayout

<!-- Generated from src/web/packages/ui-contracts/src/layout/SectionLayout/SectionLayout.contract.ts: node scripts/component-docs.mjs -->

A list of sections with the open one beside it, each section a page with its own address: settings. Parts of one page: `Tabs`; details of a record: `SidePanel`.

```tsx
import { SectionLayout } from '@moderato-dev/ui-contracts/components';

<SectionLayout label="Settings" items={items} currentId="mail" listTo="/settings" {...props}>
  {children}
</SectionLayout>
```

## Behaviour

- Keyboard: Tab goes through the links of the list, then the open section; Enter opens a section.
- Accessibility: The list is a navigation named by `label`; the open section has `aria-current="page"`.
- On a narrow screen: the list alone, or the open section alone with a link back to the list.
- Follows its own width, not that of the window.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`label` (required)|`string`||Name of the list; also the text of the link back.|
|`items` (required)|`readonly SectionItem[]`||The sections, in the order they are shown.|
|`currentId`|`string \| undefined`||`id` of the open section; none: only the list is open.|
|`listTo` (required)|`string`||App path of the list alone, for the way back on a narrow screen.|
|`children` (required)|`ReactNode`||Content of the open section; without one, a hint beside the list that a narrow screen does not show.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Types

```ts
/** One section in the list. */
export interface SectionItem {
  /** Unique in the list; ends the test id of its link (`<testId>-<id>`). */
  id: string;
  /** Name of the section. */
  label: string;
  /** One line below the name: what the user finds there. */
  description?: string;
  /** App path of the section. */
  to: string;
}
```
