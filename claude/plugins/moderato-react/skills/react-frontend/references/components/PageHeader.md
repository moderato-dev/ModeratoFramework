# PageHeader

<!-- Generated from src/web/packages/ui-contracts/src/layout/PageHeader/PageHeader.contract.ts: node scripts/component-docs.mjs -->

Top of every page: its title, the way back and the actions for the whole page.

```tsx
import { PageHeader } from '@moderato-dev/ui-contracts/components';

<PageHeader
  title="Daily account"
  description="BE68 5390 0754 7034"
  breadcrumbs={[{ label: 'Accounts', to: '/accounts' }, { label: 'Daily account' }]}
  actions={<Button variant="primary">Transfer</Button>}
/>
```

## Behaviour

- Keyboard: None of its own; breadcrumbs and actions are in the tab order.
- Accessibility: `title` is the only `<h1>` of the page; the breadcrumbs are a named navigation, the last one has `aria-current="page"`.
- The last breadcrumb is the page itself and never a link.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`title` (required)|`string`||The page's `h1`.|
|`description`|`string`||One line below the title.|
|`actions`|`ReactNode`||Buttons or links for the whole page.|
|`breadcrumbs`|`readonly { label: string; to?: string }[]`||The way from the start to this page; `to` is the app path of a step.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|
