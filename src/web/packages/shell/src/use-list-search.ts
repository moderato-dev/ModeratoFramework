import { paginationOf, type PagedResult } from '@moderato-dev/api';
import type { PaginationProps, SortDirection, TableSort } from '@moderato-dev/ui-contracts';
import { useNavigate, useSearch, type AnyRoute } from '@tanstack/react-router';
import { useEffect, useRef, useState } from 'react';

const defaultDebounceMs = 300;

/** The base fields every list search has. */
export interface ListQuery {
  page: number;
  pageSize: number;
  q: string;
  sort?: string;
  direction?: SortDirection;
}

// A `PagedResult`; `totalPages` may be optional in a generated client.
type PageOf = Pick<PagedResult<unknown>, 'page' | 'pageSize' | 'totalItems'> & {
  totalPages?: number | undefined;
};

export interface ListSearch<S extends ListQuery> {
  /** The validated URL state for the query function: `listHalls(list.query)`. */
  query: S;
  /** `query` with the filter values the user is still typing: bind inputs to it. */
  filters: S;
  /**
   * Spread on `<Table>`: controlled sort (only a sortable list) and, while a filter is active, `onClearFilters`. Both
   * go back to page 1 and push a history entry.
   */
  table: {
    sort?: TableSort;
    onSortChange?: (sort: TableSort) => void;
    onClearFilters?: () => void;
  };
  /** `Pagination` props from a `PagedResult` (test id `pagination`; a second list on the page sets its own after the spread), or `null` while loading or for a single page. */
  pagination: (data: PageOf | undefined) => PaginationProps | null;
  /**
   * `Table`'s `isLoading`: no data yet, or a page beyond the last one, which goes to the last page (replacing the
   * history entry). A list without items stays where it is: that one is empty.
   */
  isLoading: (data: PageOf | undefined) => boolean;
  /** Changes filters and goes back to page 1: debounced (typing) and replacing the history entry. */
  setFilters: (patch: Partial<Omit<S, 'page' | 'pageSize' | 'sort' | 'direction'>>) => void;
}

// Only the fields of the route's schema: a passed-through `?sort=` or `?tab=` is no sort and no filter.
const fieldsOf = (route: AnyRoute): string[] => {
  const schema = route.options.validateSearch as { shape?: Record<string, unknown> } | undefined;
  return Object.keys(schema?.shape ?? {});
};

const noFilterFields = ['page', 'pageSize', 'sort', 'direction'];

export interface UseListSearchOptions {
  /** Delay before typed filters reach the URL. Default 300 ms. */
  debounceMs?: number;
}

/**
 * The state of a list page in the URL (ADR-0056): page and sort changes push a history entry
 * (back works), filters replace it while typing. Writes keep every other search param.
 */
export function useListSearch<R extends AnyRoute>(
  route: R,
  { debounceMs = defaultDebounceMs }: UseListSearchOptions = {},
): ListSearch<R['types']['fullSearchSchema'] & ListQuery> {
  type S = R['types']['fullSearchSchema'] & ListQuery;
  const query = useSearch({ from: route.id as never }) as S;
  const navigate = useNavigate();
  const [pending, setPending] = useState<Partial<S>>({});
  const lastPage = useRef<number>(undefined);
  const timer = useRef<ReturnType<typeof setTimeout>>(undefined);
  useEffect(
    () => () => {
      clearTimeout(timer.current);
    },
    [],
  );

  const write = (patch: Record<string, unknown>, replace: boolean): Promise<void> =>
    navigate({
      to: '.',
      search: (prev: Record<string, unknown>) => ({ ...prev, ...patch }),
      replace,
    } as never);

  const isBeyondLastPage = (data: PageOf): boolean => {
    const totalPages = data.totalPages ?? 0;
    const isBeyond = totalPages > 0 && data.page > totalPages;
    // Not for the previous page's data, still shown while the last page loads (`keepPreviousData`).
    if (isBeyond && data.page === query.page) {
      lastPage.current = totalPages;
    }
    return isBeyond;
  };
  useEffect(() => {
    const page = lastPage.current;
    lastPage.current = undefined;
    if (page !== undefined) {
      void write({ page }, true);
    }
  });

  const writeFilters = (next: Partial<S>, replace: boolean): void => {
    void write({ ...next, page: 1 }, replace).then(() => {
      setPending((current) => (current === next ? {} : current));
    });
  };
  const setFilters: ListSearch<S>['setFilters'] = (patch) => {
    const next = { ...pending, ...patch } as Partial<S>;
    setPending(next);
    clearTimeout(timer.current);
    timer.current = setTimeout(() => {
      writeFilters(next, true);
    }, debounceMs);
  };

  const fields = fieldsOf(route);
  const filters = { ...query, ...pending };
  const filterFields = fields.filter((field) => !noFilterFields.includes(field));
  const hasActiveFilter = filterFields.some(
    (field) => ![undefined, null, ''].includes(filters[field] as never),
  );
  const clearFilters = (): void => {
    // Every field, also one just emptied: its own write is still pending and is dropped here.
    const cleared = Object.fromEntries(
      filterFields.map((field) => [field, field === 'q' ? '' : undefined]),
    ) as Partial<S>;
    clearTimeout(timer.current);
    setPending(cleared);
    writeFilters(cleared, false);
  };

  const { sort, direction = 'ascending' } = query as ListQuery;
  const table: ListSearch<S>['table'] = {
    ...(fields.includes('sort') && sort !== undefined
      ? {
          sort: { column: sort, direction },
          onSortChange: (next: TableSort) => {
            void write({ sort: next.column, direction: next.direction, page: 1 }, false);
          },
        }
      : {}),
    ...(hasActiveFilter ? { onClearFilters: clearFilters } : {}),
  };

  return {
    query,
    filters,
    table,
    pagination: (data) =>
      data && (data.totalPages ?? 0) > 1 && !isBeyondLastPage(data)
        ? {
            testId: 'pagination',
            ...paginationOf({ ...data, totalPages: data.totalPages ?? 0 }, (next) => {
              void write({ page: next }, false);
            }),
            onPageSizeChange: (size) => {
              void write({ pageSize: size, page: 1 }, false);
            },
          }
        : null,
    isLoading: (data) => data === undefined || isBeyondLastPage(data),
    setFilters,
  };
}
