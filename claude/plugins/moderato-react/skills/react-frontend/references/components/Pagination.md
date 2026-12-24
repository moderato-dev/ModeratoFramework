# Pagination

<!-- Generated from src/web/packages/ui-contracts/src/navigation/Pagination/Pagination.contract.ts: node scripts/component-docs.mjs -->

Walks through the pages of a list that the server returns in parts, below its `Table`.

```tsx
import { Pagination } from '@moderato-dev/ui-contracts/components';

<Pagination
  page={page}
  pageSize={pageSize}
  totalItems={totalItems}
  totalPages={totalPages}
  onPageChange={setPage}
  onPageSizeChange={(size) => {
    setPageSize(size);
    setPage(1);
  }}
/>
```

## Behaviour

- Keyboard: Tab reaches every page button; Enter or Space opens the page.
- Accessibility: A named navigation; `aria-current="page"` on the current page; the new range is announced.
- Shows the first, last, current and neighbouring pages. Keep page and page size in the URL.
- The controls get the test id with `-previous`, `-next`, `-page-<n>` and `-page-size` behind it.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`page` (required)|`number`||The current page; the first is 1, as in `PagedResult`.|
|`pageSize` (required)|`number`||Rows per page.|
|`totalItems` (required)|`number`||Rows in the whole list.|
|`totalPages` (required)|`number`||Pages in the whole list.|
|`pageSizeOptions`|`readonly number[]`|`[10, 25, 50, 100]`|The page sizes to choose from.|
|`testId`|`string`||Forwarded to `data-testid` for Playwright (`getByTestId`).|

## Events

|Name|Type|Default|What|
|-|-|-|-|
|`onPageChange` (required)|`(page: number) => void`||The user chose another page; gets its number.|
|`onPageSizeChange`|`(pageSize: number) => void`||The user chose another page size: also go back to page 1. Leave out to hide the choice.|
