import { createMemoryHistory, createRoute, RouterProvider } from '@tanstack/react-router';
import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import {
  createAppRouter,
  createShellQueryClient,
  listSearch,
  rootRoute,
  useListSearch,
  useSidePanel,
} from '../src/index.js';

const hallsRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'halls',
  validateSearch: listSearch(),
  component: HallsPage,
});

function HallsPage() {
  const list = useListSearch(hallsRoute);
  const hall = useSidePanel('hall');
  return (
    <>
      <output data-testid="panel">{hall.panel.isOpen ? `open: ${hall.id ?? ''}` : 'closed'}</output>
      <output data-testid="filtered">{String(list.table.onClearFilters !== undefined)}</output>
      <button
        type="button"
        data-testid="open"
        onClick={() => {
          hall.open('42');
        }}
      />
      <button
        type="button"
        data-testid="open-other"
        onClick={() => {
          hall.open('43');
        }}
      />
      <button
        type="button"
        data-testid="close"
        onClick={() => {
          hall.panel.onOpenChange(false);
        }}
      />
    </>
  );
}

function renderAt(path: string) {
  const router = createAppRouter(rootRoute.addChildren([hallsRoute]), createShellQueryClient(), {
    history: createMemoryHistory({ initialEntries: [path] }),
  });
  render(<RouterProvider router={router} />);
  return router;
}

describe('useSidePanel', () => {
  it.each([
    ['text', '/halls?hall=main'],
    ['a number', '/halls?hall=42'],
  ])('opens the panel from a link with %s', async (_, path) => {
    renderAt(path);
    expect(await screen.findByTestId('panel')).toHaveTextContent(
      `open: ${path.split('=')[1] ?? ''}`,
    );
  });

  it('is closed without the param or with an empty one', async () => {
    renderAt('/halls?hall=');
    expect(await screen.findByTestId('panel')).toHaveTextContent('closed');
  });

  it('writes what is open to the URL, keeps the list state, and Back closes it', async () => {
    const router = renderAt('/halls?page=2');
    await userEvent.click(await screen.findByTestId('open'));
    await waitFor(() => {
      expect(screen.getByTestId('panel')).toHaveTextContent('open: 42');
    });
    expect(router.state.location.search).toMatchObject({ page: 2, hall: '42' });
    router.history.back();
    await waitFor(() => {
      expect(screen.getByTestId('panel')).toHaveTextContent('closed');
    });
  });

  it('removes the param on closing', async () => {
    const router = renderAt('/halls?page=2&hall=42');
    await userEvent.click(await screen.findByTestId('close'));
    await waitFor(() => {
      expect(screen.getByTestId('panel')).toHaveTextContent('closed');
    });
    expect(router.state.location.search).not.toHaveProperty('hall');
    expect(router.state.location.search).toMatchObject({ page: 2 });
  });

  it('leaves the page where it is scrolled on opening, switching and closing', async () => {
    const router = renderAt('/halls');
    await screen.findByTestId('open');
    const scrollTo = vi.spyOn(window, 'scrollTo').mockImplementation(() => undefined);
    const rendered = vi.fn();
    // The router scrolls in its own `onRendered` listener, which runs before this one.
    router.subscribe('onRendered', rendered);
    try {
      for (const [index, button] of ['open', 'open-other', 'close'].entries()) {
        await userEvent.click(screen.getByTestId(button));
        await waitFor(() => {
          expect(rendered).toHaveBeenCalledTimes(index + 1);
        });
        expect(scrollTo, button).not.toHaveBeenCalled();
      }
    } finally {
      scrollTo.mockRestore();
    }
  });

  it('is no filter of the list', async () => {
    renderAt('/halls?hall=42');
    expect(await screen.findByTestId('filtered')).toHaveTextContent('false');
  });
});
