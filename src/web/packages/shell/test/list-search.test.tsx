import {
  createMemoryHistory,
  createRoute,
  RouterProvider,
  stripSearchParams,
} from '@tanstack/react-router';
import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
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

function renderAt(path: string) {
  const history = createMemoryHistory({ initialEntries: [path] });
  const router = createAppRouter(
    rootRoute.addChildren([hallsRoute, plainRoute]),
    createShellQueryClient(),
    { history },
  );
  render(<RouterProvider router={router} />);
  return { router, history };
}

const query = async () =>
  JSON.parse((await screen.findByLabelText('query')).textContent) as Record<string, unknown>;

describe('List search: the state of a list page lives in the URL', () => {
  it('reads page, size, text, sort and filters from the URL', async () => {
    renderAt('/halls?page=2&pageSize=50&q=ada&sort=capacity&direction=descending&status=open');
    expect(await query()).toEqual({
      page: 2,
      pageSize: 50,
      q: 'ada',
      sort: 'capacity',
      direction: 'descending',
      status: 'open',
    });
    expect(screen.getByLabelText('sort')).toHaveTextContent(
      JSON.stringify({ column: 'capacity', direction: 'descending' }),
    );
  });

  it('falls back to defaults for missing or hand-edited values', async () => {
    renderAt('/halls?page=-1&pageSize=1000&sort=password&direction=up&status=lost');
    expect(await query()).toEqual({
      page: 1,
      pageSize: 25,
      q: '',
      sort: 'name',
      direction: 'ascending',
    });
  });

  it('pushes a page change to history and keeps the other search params', async () => {
    const { router, history } = renderAt('/halls?tab=history&q=ada');
    await screen.findByLabelText('query');
    const before = history.length;
    await userEvent.click(screen.getByRole('button', { name: 'Page 2' }));
    await waitFor(() => {
      expect(router.state.location.search).toEqual({ tab: 'history', q: 'ada', page: 2 });
    });
    expect(history.length).toBe(before + 1);
  });

  it('goes back to the first page when the sort changes', async () => {
    const { router } = renderAt('/halls?page=3');
    await userEvent.click(await screen.findByRole('button', { name: 'Biggest first' }));
    await waitFor(() => {
      expect(router.state.location.search).toEqual({ sort: 'capacity', direction: 'descending' });
    });
  });

  it('goes back to the first page when a filter changes', async () => {
    const { router } = renderAt('/halls?page=3');
    await userEvent.click(await screen.findByRole('button', { name: 'Open only' }));
    await waitFor(() => {
      expect(router.state.location.search).toEqual({ status: 'open' });
    });
  });

  it('leaves defaults out of the URL', async () => {
    const { router } = renderAt('/halls?sort=capacity&direction=descending');
    await userEvent.click(await screen.findByRole('button', { name: 'By name' }));
    await waitFor(() => {
      expect(router.state.location.href).toBe('/halls');
    });
  });

  it('shows typed text at once and writes it to the URL debounced, replacing history', async () => {
    const { router, history } = renderAt('/halls?page=2');
    const input = await screen.findByRole('textbox', { name: 'Search' });
    const before = history.length;
    await userEvent.type(input, 'ada');
    expect(input).toHaveValue('ada');
    expect(router.state.location.search).toEqual({ page: 2 });
    await waitFor(() => {
      expect(router.state.location.search).toEqual({ q: 'ada' });
    });
    expect(history.length).toBe(before);
  });

  it('gives Pagination props only when there is more than one page', async () => {
    renderAt('/halls');
    const pagination = JSON.parse(
      (await screen.findByLabelText('pagination')).textContent,
    ) as unknown[];
    expect(pagination[0]).toMatchObject({ page: 1, pageSize: 25, totalItems: 60, totalPages: 3 });
    expect(pagination.slice(1)).toEqual([null, null]);
  });

  it('gives a list without sort columns no table sort', async () => {
    renderAt('/cards?sort=name');
    expect(await screen.findByLabelText('table')).toHaveTextContent('{}');
  });
});
