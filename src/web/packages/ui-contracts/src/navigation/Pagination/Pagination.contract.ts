import type { BaseProps } from '../../base.js';

/**
 * Walks through the pages of a list that the server returns in parts, below its `Table`.
 * @keyboard Tab reaches every page button; Enter or Space opens the page.
 * @a11y A named navigation; `aria-current="page"` on the current page; the new range is announced.
 * @behaviour Shows the first, last, current and neighbouring pages. Keep page and page size in the URL.
 * @behaviour The controls get the test id with `-previous`, `-next`, `-page-<n>` and `-page-size` behind it.
 */
export interface PaginationProps extends BaseProps {
  /** The current page; the first is 1, as in `PagedResult`. */
  page: number;
  /** Rows per page. */
  pageSize: number;
  /** Rows in the whole list. */
  totalItems: number;
  /** Pages in the whole list. */
  totalPages: number;
  /** The user chose another page; gets its number. */
  onPageChange: (page: number) => void;
  /** The user chose another page size: also go back to page 1. Leave out to hide the choice. */
  onPageSizeChange?: (pageSize: number) => void;
  /** The page sizes to choose from. @defaultValue `[10, 25, 50, 100]` */
  pageSizeOptions?: readonly number[];
}
