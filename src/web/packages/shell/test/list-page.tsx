// A list page over `useListSearch` for list-search.test.tsx: outputs show its state, buttons call its writes.
import {
  createMemoryHistory,
  createRoute,
  RouterProvider,
  stripSearchParams,
} from '@tanstack/react-router';
import { render, screen } from '@testing-library/react';
import { z } from 'zod/mini';
import {
  createAppRouter,
  createShellQueryClient,
  listDefaults,
  listSearch,
  rootRoute,
  useListSearch,
} from '../src/index.js';

const hallsSearch = listSearch(['name', 'capacity'], {
  sort: 'name',
  filters: { status: z.enum(['open', 'closed']) },
});

const hallsRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'halls',
  validateSearch: hallsSearch,
  search: { middlewares: [stripSearchParams(listDefaults(hallsSearch))] },
  component: HallsPage,
});

const threePages = { page: 1, pageSize: 25, totalItems: 60, totalPages: 3 };
const onePage = { page: 1, pageSize: 25, totalItems: 3, totalPages: 1 };

function HallsPage() {
  const list = useListSearch(hallsRoute);
  const pages = list.pagination(threePages);
  return (
    <>
      <output aria-label="query">{JSON.stringify(list.query)}</output>
      <output aria-label="pagination">
        {JSON.stringify([pages, list.pagination(onePage), list.pagination(undefined)])}
      </output>
      <output aria-label="sort">{JSON.stringify(list.table.sort)}</output>
      <input
        aria-label="Search"
        value={list.filters.q}
        onChange={(e) => {
          list.setFilters({ q: e.target.value });
        }}
      />
      <button
        type="button"
        onClick={() => {
          list.setFilters({ status: 'open' });
        }}
      >
        Open only
      </button>
      <button
        type="button"
        onClick={() => list.table.onSortChange?.({ column: 'capacity', direction: 'descending' })}
      >
        Biggest first
      </button>
      <button
        type="button"
        onClick={() => list.table.onSortChange?.({ column: 'name', direction: 'ascending' })}
      >
        By name
      </button>
      {list.table.onClearFilters ? (
        <button type="button" onClick={list.table.onClearFilters}>
          Clear filters
        </button>
      ) : null}
      <button type="button" onClick={() => pages?.onPageChange(2)}>
        Page 2
      </button>
    </>
  );
}

const plainRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'cards',
  validateSearch: listSearch(),
  component: CardsPage,
});

function CardsPage() {
  const list = useListSearch(plainRoute);
  return <output aria-label="table">{JSON.stringify(list.table)}</output>;
}

const ordersRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'orders',
  validateSearch: listSearch(),
  component: OrdersPage,
});

// What the orders page showed, in order: 30 orders, 25 per page; `?q=none` finds nothing.
export const shown: string[] = [];

function OrdersPage() {
  const list = useListSearch(ordersRoute);
  const { page, pageSize, q } = list.query;
  const totalItems = q === 'none' ? 0 : 30;
  const data = { page, pageSize, totalItems, totalPages: Math.ceil(totalItems / pageSize) };
  const isEmpty = (page - 1) * pageSize >= totalItems;
  const state = list.isLoading(data) ? 'loading' : isEmpty ? 'empty' : `page ${String(page)}`;
  const pages = list.pagination(data);
  shown.push(pages ? `${state} of ${String(pages.totalPages)}` : state);
  return (
    <output aria-label="orders">
      {state} {String(list.isLoading(undefined))}
    </output>
  );
}

export function renderAt(path: string) {
  const history = createMemoryHistory({ initialEntries: [path] });
  const router = createAppRouter(
    rootRoute.addChildren([hallsRoute, plainRoute, ordersRoute]),
    createShellQueryClient(),
    { history },
  );
  render(<RouterProvider router={router} />);
  return { router, history };
}

export const query = async () =>
  JSON.parse((await screen.findByLabelText('query')).textContent) as Record<string, unknown>;
