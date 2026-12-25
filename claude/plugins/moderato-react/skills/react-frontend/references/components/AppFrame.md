# AppFrame

<!-- Generated from src/web/packages/ui-contracts/src/layout/AppFrame/AppFrame.contract.ts: node scripts/component-docs.mjs -->

The frame around every page, once per app in its `Layout`: header with navigation, and the page below it. Inside a page: `PageHeader`, `Stack`, `Card`.

```tsx
import { AppFrame } from '@moderato-dev/ui-contracts/components';

<AppFrame
  navigationLabel="Main"
  navigation={
    <>
      <Link to="/orders" variant="standalone">
        Orders
      </Link>
      <Link to="/customers" variant="standalone">
        Customers
      </Link>
    </>
  }
  actions={
    <>
      <Text tone="muted">Kim Peeters</Text>
      <Button size="sm">Sign out</Button>
    </>
  }
>
  <Stack gap="lg">
    <PageHeader
      title="New order"
      description="An order holds the articles until it is paid. When the payment does not arrive in time, the articles go back in stock and the customer gets a message about it."
    />
    <Card title="Customer">
      <TextField name="name" label="Name" value="" onChange={() => undefined} />
    </Card>
  </Stack>
</AppFrame>
```

## Behaviour

- Keyboard: The first Tab shows a "skip to content" link; Enter moves the focus to the page.
- Accessibility: The landmarks `<header>`, a named `<nav>` and the only `<main>`: pages render none of them.
- Gives the page its side margins and largest width, so pages set neither. On a narrow screen the header wraps.
- The `<nav>` has the test id `navigation`.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`navigation` (required)|`ReactNode`||`Link`s with `variant="standalone"`, from the features the user may use; then a `Breadcrumb`, if the app has one.|
|`navigationLabel` (required)|`string`||Name of the navigation for a screen reader, e.g. "Main".|
|`actions`|`ReactNode`||On the other side of the header: who is signed in, sign out, colour scheme.|
|`children` (required)|`ReactNode`||The page.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|
