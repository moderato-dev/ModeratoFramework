# SidePanel

<!-- Generated from src/web/packages/ui-contracts/src/overlays/SidePanel/SidePanel.contract.ts: node scripts/component-docs.mjs -->

Details of one thing beside the list or page it comes from. A decision: `Dialog`; details that need the whole page: a page.

```tsx
import { SidePanel } from '@moderato-dev/ui-contracts/components';

<SidePanel
  isOpen={hall !== undefined}
  onOpenChange={() => {
    setHallId(undefined);
  }}
  title={hall?.name ?? ''}
  main={
    <Table
      caption="Halls"
      columns={[
        { id: 'name', header: 'Name', isRowHeader: true, cell: (row) => row.name },
        { id: 'seats', header: 'Seats', align: 'end', cell: (row) => row.seats },
      ]}
      rows={halls}
      getRowId={(row) => row.id}
      onRowAction={setHallId}
    />
  }
  {...props}
>
  {children ?? (
    <DescriptionList items={[{ term: 'Seats', description: String(hall?.seats ?? '') }]} />
  )}
</SidePanel>

<SidePanel
  isOpen
  onOpenChange={fn()}
  title="Setting Tenant/Reservations:Orders:MaxTicketsPerOrder"
  main={<Text>Settings</Text>}
>
  <DescriptionList items={[{ term: 'New', description: '6' }]} />
</SidePanel>
```

## Behaviour

- Keyboard: Escape in the panel closes it. Modal: Tab stays inside the panel. Not modal: Tab goes through `main` and the panel.
- Accessibility: Named by `title`. Not modal: a `region`; a new title is announced. Modal: a `dialog`, `main` cannot be reached.
- Not modal: `main` and the panel are side by side and both stay usable; on a narrow screen the panel comes below.
- Modal: `main` is dimmed and a click outside the panel closes it.
- A long word in the title wraps.
- Controlled: Escape, the close button and a click outside only call `onOpenChange(false)`.
- The focus goes into the panel when the user opens it and returns on closing to where it was, or to the record chosen last. A not modal panel that is open from the start (a deep link) leaves the focus alone.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`isOpen` (required)|`boolean`||Open or closed. Keep it in the URL with `useSidePanel` of the shell, so a link opens the panel too.|
|`title` (required)|`string`||Heading of the panel: the name of the thing shown.|
|`main` (required)|`ReactNode`||The list or page the panel belongs to; always shown.|
|`children` (required)|`ReactNode`||Content of the panel; on the page only while open.|
|`actions`|`ReactNode`||Action buttons, shown last in the panel.|
|`isModal`|`boolean`|`false`|`true` when the user must finish or close the panel first, e.g. to edit; `false` to walk through a list.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Events

|Name|Type|Default|What|
|-|-|-|-|
|`onOpenChange` (required)|`(isOpen: boolean) => void`||The user wants to close the panel; gets `false`.|
