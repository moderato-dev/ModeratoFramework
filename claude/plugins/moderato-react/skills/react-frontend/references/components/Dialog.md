# Dialog

<!-- Generated from src/web/packages/ui-contracts/src/overlays/Dialog/Dialog.contract.ts: node scripts/component-docs.mjs -->

Asks for a decision or a few fields before the user goes on. Extra information: `Popover`; a long form: a page.

```tsx
import { Dialog } from '@moderato-dev/ui-contracts/components';

<Dialog
  isOpen={isOpen}
  onOpenChange={setOpen}
  title="Close this account?"
  actions={
    <>
      <Button
        onPress={() => {
          setOpen(false);
        }}
      >
        Cancel
      </Button>
      <Button
        variant="danger"
        onPress={() => {
          setOpen(false);
        }}
      >
        Close account
      </Button>
    </>
  }
  {...props}
>
  <Text>The balance must be zero. This cannot be undone.</Text>
</Dialog>
```

## Behaviour

- Keyboard: Tab stays inside the dialog; Escape closes it when `isDismissable`.
- Accessibility: A modal `dialog` named by `title`; the page behind it cannot be reached.
- Controlled: Escape, the backdrop and the close button only call `onOpenChange(false)`.
- The focus goes into the dialog and returns to the element that opened it.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`isOpen` (required)|`boolean`||Open or closed.|
|`title` (required)|`string`||Heading that says what is asked.|
|`children` (required)|`ReactNode`||The content; on the page only while open.|
|`actions`|`ReactNode`||Action buttons, shown last.|
|`role`|`'dialog' \| 'alertdialog'`|`'dialog'`|`alertdialog` for a confirmation that interrupts, e.g. before deleting.|
|`isDismissable`|`boolean`|`true`|Escape, the backdrop and a close button close the dialog.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Events

|Name|Type|Default|What|
|-|-|-|-|
|`onOpenChange` (required)|`(isOpen: boolean) => void`||The user wants to close the dialog; gets `false`.|
