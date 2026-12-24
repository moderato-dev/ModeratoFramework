# Link

<!-- Generated from src/web/packages/ui-contracts/src/actions/Link/Link.contract.ts: node scripts/component-docs.mjs -->

Goes to another page of the app or to another site. To start an action: `Button`.

```tsx
import { Link } from '@moderato-dev/ui-contracts/components';

<Link to="/terms">terms</Link>

<Link to="/accounts" variant="standalone">
  All accounts
</Link>
```

## Behaviour

- Keyboard: Enter follows the link.
- Accessibility: A native `<a href>`: the text says where it goes, never "click here".
- A plain click navigates inside the app without a page load; a modified click (Ctrl, Shift, middle) does what the browser does.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`to` (required)|`string`||App path (`/accounts/42`), or an absolute URL with `isExternal`.|
|`children` (required)|`ReactNode`||Text that names the target.|
|`isExternal`|`boolean`|`false`|Another site: the browser navigates, not the app.|
|`variant`|`'inline' \| 'standalone'`|`'inline'`|`inline` in running text, `standalone` on its own line.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|
