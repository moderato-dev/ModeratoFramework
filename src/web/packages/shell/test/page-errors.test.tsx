import type { UiComponents } from '@moderato-dev/ui-contracts';
import { useQuery, useSuspenseQuery } from '@tanstack/react-query';
import { createRoute } from '@tanstack/react-router';
import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import type { ReactNode } from 'react';
import { describe, expect, it } from 'vitest';
import { appFetch, defineFeature, rootRoute, type ShellRouterContext } from '../src/index.js';
import { testApp } from '../src/testing.js';

interface Props {
  testId?: string;
  children?: ReactNode;
  actions?: ReactNode;
  onPress?: () => void;
}
const box = ({ testId, children, actions }: Props) => (
  <div data-testid={testId}>
    {children}
    {actions}
  </div>
);
const components = {
  Alert: box,
  EmptyState: box,
  Text: box,
  ToastProvider: box,
  Button: ({ testId, children, onPress }: Props) => (
    <button type="button" data-testid={testId} onClick={onPress}>
      {children}
    </button>
  ),
} as unknown as UiComponents;

const orderQuery = {
  queryKey: ['order'],
  queryFn: () => appFetch<{ title: string }>('/api/order'),
};

function OrderPage() {
  const { data } = useSuspenseQuery(orderQuery);
  return <p data-testid="order">{data.title}</p>;
}

function LoadedOrderPage() {
  return <OrderPage />;
}

// As a list page does: the query has no loader and does not suspend.
function OrdersPage() {
  const { data } = useQuery(orderQuery);
  return <p data-testid={data ? 'order' : 'loading'}>{data?.title}</p>;
}

function HomePage() {
  const { data } = useQuery({ queryKey: ['home'], queryFn: () => appFetch('/api/home') });
  return <p data-testid={data ? 'home' : 'loading'} />;
}

// Two queries: the slow one fails after the other already replaced the page by its problem.
function SeatsPage() {
  const seats = useQuery({ queryKey: ['seats'], queryFn: () => appFetch('/api/seats') });
  const prices = useQuery({ queryKey: ['prices'], queryFn: () => appFetch('/api/prices') });
  return <p data-testid={seats.data && prices.data ? 'seats' : 'loading'} />;
}

const feature = defineFeature({
  id: 'orders',
  routes: [
    createRoute({
      getParentRoute: () => rootRoute,
      path: '/',
      component: HomePage,
    }),
    createRoute({ getParentRoute: () => rootRoute, path: 'order', component: OrderPage }),
    createRoute({ getParentRoute: () => rootRoute, path: 'orders', component: OrdersPage }),
    createRoute({ getParentRoute: () => rootRoute, path: 'seats', component: SeatsPage }),
    createRoute({
      getParentRoute: () => rootRoute,
      path: 'loaded-order',
      loader: ({ context }) =>
        (context as ShellRouterContext).queryClient.query({ ...orderQuery, staleTime: 'static' }),
      component: LoadedOrderPage,
    }),
  ],
});

const Layout = ({ children }: { children: ReactNode }) => (
  <>
    <nav data-testid="menu" />
    {children}
  </>
);

const order = () => Response.json({ title: 'Swan Lake' });
const failed = (status: number) => () => Response.json({ status, title: 'Failed' }, { status });

function renderWith(path: string, answer: (url: string) => Response | Promise<Response>) {
  const fetch = ({ url }: Request) => Promise.resolve(answer(url));
  const app = testApp({ features: [feature], components, fetch, path, layout: Layout });
  render(app.element);
  return app;
}

// The API stays down and counts its calls; it stops answering when a page keeps asking.
function renderDown(path: string, status = 500) {
  let calls = 0;
  const app = renderWith(path, () => {
    calls += 1;
    return calls > 20 ? new Promise<Response>(() => undefined) : failed(status)();
  });
  return { ...app, calls: () => calls };
}

const settled = () => new Promise((resolve) => setTimeout(resolve, 100));

const renderPage = (path: string, ...answers: (() => Response)[]) =>
  renderWith(path, () => (answers.length > 1 ? answers.shift() : answers[0])!());

const pages = ['/order', '/orders', '/loaded-order'];

describe('A page that cannot show its data', () => {
  it.each(pages)(
    'shows the not-found page inside the layout when the API answers 404 (%s)',
    async (path) => {
      renderPage(path, failed(404));
      expect(await screen.findByTestId('page-not-found')).toBeInTheDocument();
      expect(screen.getByTestId('menu')).toBeInTheDocument();
    },
  );

  it.each(pages)(
    'shows any other error as a problem inside the layout, and the page after a retry (%s)',
    async (path) => {
      renderPage(path, failed(500), order);
      const retry = await screen.findByTestId('problem-retry');
      expect(screen.getByTestId('problem')).toBeInTheDocument();
      expect(screen.getByTestId('menu')).toBeInTheDocument();
      await userEvent.click(retry);
      expect(await screen.findByTestId('order')).toHaveTextContent('Swan Lake');
    },
  );

  it('asks the API again when the user comes back to a page that failed', async () => {
    const { router } = renderPage('/order', failed(404), order);
    await screen.findByTestId('page-not-found');
    await router.navigate({ to: '/' });
    await router.navigate({ to: '/order' });
    expect(await screen.findByTestId('order')).toHaveTextContent('Swan Lake');
  });

  it.each(['/seats', '/loaded-order'])(
    'asks the API again for each of two pages that failed (%s last)',
    async (last) => {
      let isDown = true;
      const { router } = renderWith('/orders', () => (isDown ? failed(500)() : order()));
      await screen.findByTestId('problem');
      await router.navigate({ to: last });
      await screen.findByTestId('problem');
      isDown = false;
      await router.navigate({ to: '/' });
      await router.navigate({ to: last });
      await screen.findByTestId(last === '/seats' ? 'seats' : 'order');
      await router.navigate({ to: '/orders' });
      expect(await screen.findByTestId('order')).toHaveTextContent('Swan Lake');
    },
  );

  it('asks the API again for a query that failed after the page already showed its problem', async () => {
    let isDown = true;
    let failSlowly: (answer: Response) => void = () => undefined;
    const slow = new Promise<Response>((resolve) => {
      failSlowly = resolve;
    });
    const { router, queryClient } = renderWith('/seats', (url) => {
      if (!isDown) {
        return order();
      }
      return url.endsWith('/api/prices') ? slow : failed(500)();
    });
    await screen.findByTestId('problem');
    failSlowly(failed(500)());
    await waitFor(() => {
      expect(queryClient.isFetching()).toBe(0);
    });
    isDown = false;
    await router.navigate({ to: '/orders' });
    await screen.findByTestId('order');
    await router.navigate({ to: '/seats' });
    expect(await screen.findByTestId('seats')).toBeInTheDocument();
  });

  it.each(pages)(
    'shows the problem again when a retry fails, and asks the API once per retry (%s)',
    async (path) => {
      const { calls } = renderDown(path);
      for (const expected of [2, 3]) {
        await userEvent.click(await screen.findByTestId('problem-retry'));
        await settled();
        expect(screen.getByTestId('problem')).toBeInTheDocument();
        expect(calls()).toBe(expected);
      }
    },
  );

  it.each(pages.flatMap((from) => pages.filter((to) => to !== from).map((to) => [from, to])))(
    'shows the problem of the next page that fails too, and asks the API once (%s to %s)',
    async (from, to) => {
      const { calls, router } = renderDown(from, 400);
      await screen.findByTestId('problem');
      await router.navigate({ to });
      await settled();
      expect(screen.getByTestId('problem')).toBeInTheDocument();
      expect(calls()).toBe(2);
    },
  );

  it('asks the API again for a query that failed after the user left the problem', async () => {
    let isDown = true;
    let failSlowly: (answer: Response) => void = () => undefined;
    const slow = new Promise<Response>((resolve) => {
      failSlowly = resolve;
    });
    const { router, queryClient } = renderWith('/seats', (url) => {
      if (!isDown || url.endsWith('/api/home')) {
        return order();
      }
      return url.endsWith('/api/prices') ? slow : failed(500)();
    });
    await screen.findByTestId('problem');
    await router.navigate({ to: '/' });
    await screen.findByTestId('home');
    failSlowly(failed(500)());
    await waitFor(() => {
      expect(queryClient.isFetching()).toBe(0);
    });
    isDown = false;
    await router.navigate({ to: '/seats' });
    expect(await screen.findByTestId('seats')).toBeInTheDocument();
  });
});
