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

export function renderAt(path: string) {
  const history = createMemoryHistory({ initialEntries: [path] });
  const router = createAppRouter(
    rootRoute.addChildren([hallsRoute, plainRoute]),
    createShellQueryClient(),
    { history },
  );
  render(<RouterProvider router={router} />);
  return { router, history };
}

export const query = async () =>
  JSON.parse((await screen.findByLabelText('query')).textContent) as Record<string, unknown>;
