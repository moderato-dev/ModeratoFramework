import {
  createMemoryHistory,
  createRoute,
  lazyRouteComponent,
  Link,
  RouterProvider,
} from '@tanstack/react-router';
import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { createAppRouter, createShellQueryClient, rootRoute } from '../src/index.js';

describe('The app router', () => {
  it('loads a lazy page when the user shows intent (hover) on its link, before the click', async () => {
    const loadPage = vi.fn(() => Promise.resolve({ default: () => <h1>Reports</h1> }));
    const routeTree = rootRoute.addChildren([
      createRoute({
        getParentRoute: () => rootRoute,
        path: '/',
        component: () => <Link to="/reports">Reports</Link>,
      }),
      createRoute({
        getParentRoute: () => rootRoute,
        path: 'reports',
        component: lazyRouteComponent(loadPage),
      }),
    ]);
    const router = createAppRouter(routeTree, createShellQueryClient(), {
      history: createMemoryHistory({ initialEntries: ['/'] }),
    });
    render(<RouterProvider router={router} />);

    const link = await screen.findByRole('link', { name: 'Reports' });
    expect(loadPage).not.toHaveBeenCalled();
    await userEvent.hover(link);
    await waitFor(() => {
      expect(loadPage).toHaveBeenCalled();
    });
    expect(router.state.location.pathname).toBe('/');
  });
});
