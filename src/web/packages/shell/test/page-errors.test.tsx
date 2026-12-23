import type { UiComponents } from '@moderato-dev/ui-contracts';
import { useSuspenseQuery } from '@tanstack/react-query';
import { createRoute } from '@tanstack/react-router';
import { render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import type { ReactNode } from 'react';
import { describe, expect, it } from 'vitest';
import { appFetch, defineFeature, rootRoute } from '../src/index.js';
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

const feature = defineFeature({
  id: 'orders',
  routes: [
    createRoute({ getParentRoute: () => rootRoute, path: 'order', component: OrderPage }),
    createRoute({
      getParentRoute: () => rootRoute,
      path: 'loaded-order',
      loader: ({ context }) => context.queryClient.fetchQuery(orderQuery),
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
  render(testApp({ features: [feature], components, fetch, path, layout: Layout }).element);
}

describe('A page that cannot show its data', () => {
  it.each(['/order', '/loaded-order'])(
    'shows the not-found page inside the layout when the API answers 404 (%s)',
    async (path) => {
      renderPage(path, failed(404));
      expect(await screen.findByTestId('page-not-found')).toBeInTheDocument();
      expect(screen.getByTestId('menu')).toBeInTheDocument();
    },
  );

  it.each(['/order', '/loaded-order'])(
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
});
