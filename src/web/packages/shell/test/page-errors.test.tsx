import type { UiComponents } from '@moderato-dev/ui-contracts';
import { useQuery, useSuspenseQuery } from '@tanstack/react-query';
import { createRoute } from '@tanstack/react-router';
import { render, screen } from '@testing-library/react';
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

const feature = defineFeature({
  id: 'orders',
  routes: [
    createRoute({ getParentRoute: () => rootRoute, path: 'order', component: OrderPage }),
    createRoute({ getParentRoute: () => rootRoute, path: 'orders', component: OrdersPage }),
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

function renderPage(path: string, ...answers: (() => Response)[]) {
  const fetch = () => Promise.resolve((answers.length > 1 ? answers.shift() : answers[0])!());
  const app = testApp({ features: [feature], components, fetch, path, layout: Layout });
  render(app.element);
  return app;
}

describe('A page that cannot show its data', () => {
  it.each(['/order', '/orders', '/loaded-order'])(
    'shows the not-found page inside the layout when the API answers 404 (%s)',
    async (path) => {
      renderPage(path, failed(404));
      expect(await screen.findByTestId('page-not-found')).toBeInTheDocument();
      expect(screen.getByTestId('menu')).toBeInTheDocument();
    },
  );

  it.each(['/order', '/orders', '/loaded-order'])(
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
});
