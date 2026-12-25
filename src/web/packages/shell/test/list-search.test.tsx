import { screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { query, renderAt, shown } from './list-page.js';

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

  it('clears every filter at once, keeps the sort and other params, and back brings the filters back', async () => {
    const { router, history } = renderAt(
      '/halls?tab=history&page=3&q=ada&status=open&sort=capacity',
    );
    await userEvent.click(await screen.findByRole('button', { name: 'Clear filters' }));
    await waitFor(() => {
      expect(router.state.location.search).toEqual({ tab: 'history', sort: 'capacity' });
    });
    expect(screen.getByRole('textbox', { name: 'Search' })).toHaveValue('');
    expect(screen.queryByRole('button', { name: 'Clear filters' })).not.toBeInTheDocument();
    history.back();
    await waitFor(() => {
      expect(router.state.location.search).toMatchObject({ page: 3, q: 'ada', status: 'open' });
    });
  });

  it('clears text that is still being typed: it never reaches the URL', async () => {
    const { router } = renderAt('/halls');
    const input = await screen.findByRole('textbox', { name: 'Search' });
    await userEvent.type(input, 'ada');
    await userEvent.click(screen.getByRole('button', { name: 'Clear filters' }));
    await new Promise((resolve) => setTimeout(resolve, 400));
    expect(input).toHaveValue('');
    expect(router.state.location.search).toEqual({});
  });

  it('clears a filter whose text was just emptied: the old text does not come back', async () => {
    const { router } = renderAt('/halls?q=ada&status=open');
    const input = await screen.findByRole('textbox', { name: 'Search' });
    await userEvent.clear(input);
    await userEvent.click(screen.getByRole('button', { name: 'Clear filters' }));
    await waitFor(() => {
      expect(router.state.location.search).toEqual({});
    });
    expect(input).toHaveValue('');
  });

  it('has nothing to clear without an active filter: page, sort and other params are none', async () => {
    renderAt('/halls?tab=history&page=2&sort=capacity');
    await query();
    expect(screen.queryByRole('button', { name: 'Clear filters' })).not.toBeInTheDocument();
  });

  it('gives Pagination props only when there is more than one page', async () => {
    renderAt('/halls');
    const pagination = JSON.parse(
      (await screen.findByLabelText('pagination')).textContent,
    ) as unknown[];
    expect(pagination[0]).toMatchObject({
      page: 1,
      pageSize: 25,
      totalItems: 60,
      totalPages: 3,
      testId: 'pagination',
    });
    expect(pagination.slice(1)).toEqual([null, null]);
  });

  it('gives a list without sort columns no table sort', async () => {
    renderAt('/cards?sort=name');
    expect(await screen.findByLabelText('table')).toHaveTextContent('{}');
  });

  it('goes to the last page from a page beyond it, never showing an empty list or an impossible range', async () => {
    shown.length = 0;
    const { router, history } = renderAt('/orders?page=99&tab=history');
    await waitFor(() => {
      expect(router.state.location.search).toMatchObject({ page: 2, tab: 'history' });
    });
    expect(await screen.findByText(/page 2/)).toBeInTheDocument();
    expect(new Set(shown)).toEqual(new Set(['loading', 'page 2 of 2']));
    expect(history.length).toBe(1);
  });

  it('leaves a list without any item on its page: that one is empty', async () => {
    const { router } = renderAt('/orders?page=3&q=none');
    expect(await screen.findByLabelText('orders')).toHaveTextContent('empty');
    expect(router.state.location.search).toMatchObject({ page: 3 });
  });

  it('is loading as long as there is no data', async () => {
    renderAt('/orders');
    expect(await screen.findByLabelText('orders')).toHaveTextContent('page 1 true');
  });
});
