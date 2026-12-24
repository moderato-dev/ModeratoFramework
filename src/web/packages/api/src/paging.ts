/** `Moderato.Contracts.PagedResult<T>` on the wire. */
export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
  hasNext?: boolean;
  hasPrevious?: boolean;
}

/** `Moderato.Contracts.PageRequest`: 1-based page; default 25, max 100 (api.md). */
export interface PageRequest {
  page: number;
  pageSize: number;
}

export const defaultPageSize = 25;
export const maxPageSize = 100;

export function emptyPage<T>(pageSize = defaultPageSize): PagedResult<T> {
  return { items: [], page: 1, pageSize, totalItems: 0, totalPages: 0 };
}

/** Clamps user input (URL search params) to what the backend accepts. */
export function normalizePageRequest(input: Partial<PageRequest>): PageRequest {
  const page = Math.max(1, Math.trunc(input.page ?? 1) || 1);
  const pageSize = Math.min(
    maxPageSize,
    Math.max(1, Math.trunc(input.pageSize ?? defaultPageSize) || defaultPageSize),
  );
  return { page, pageSize };
}

/** 1-based inclusive range of the items shown: "26–27 of 27". */
export function pageRange(
  result: Pick<PagedResult<unknown>, 'page' | 'pageSize' | 'totalItems' | 'items'>,
): {
  from: number;
  to: number;
  total: number;
} {
  if (result.items.length === 0) {
    return { from: 0, to: 0, total: result.totalItems };
  }
  const from = (result.page - 1) * result.pageSize + 1;
  return { from, to: from + result.items.length - 1, total: result.totalItems };
}

/** Props for the `Pagination` contract. */
export function paginationOf(
  result: Pick<PagedResult<unknown>, 'page' | 'pageSize' | 'totalItems' | 'totalPages'>,
  onPageChange: (page: number) => void,
) {
  const { page, pageSize, totalItems, totalPages } = result;
  return { page, pageSize, totalItems, totalPages, onPageChange };
}

/** A sort direction of the UI (`ascending`) as `Moderato.Contracts.SortDirection` on the wire (`Ascending`). */
export function sortDirectionOf(
  direction: 'ascending' | 'descending' | undefined,
): 'Ascending' | 'Descending' {
  return direction === 'descending' ? 'Descending' : 'Ascending';
}
