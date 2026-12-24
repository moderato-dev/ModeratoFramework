import { ApiProblem, createApiFetch, useApiMutation } from '@moderato-dev/api';
import { Button } from '@moderato-dev/ui-contracts/components';
import { useQuery, useSuspenseQuery } from '@tanstack/react-query';
import { createMemoryHistory, createRoute, RouterProvider } from '@tanstack/react-router';
import { render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import type { ReactNode } from 'react';
import { describe, expect, it, vi } from 'vitest';
import {
  appFetch,
  configureApi,
  createAppRouter,
  createShellQueryClient,
  FormProblem,
  parseRuntimeConfig,
  ProblemView,
  rootRoute,
  ShellProvider,
} from '../src/index.js';
import { appVersionHeader, createAppVersionWatch } from '../src/version.js';

const failedBy = (version: string, status = 409) =>
  Response.json(
    { status, detail: 'The name is taken.' },
    { status, headers: { [appVersionHeader]: version } },
  );

function SaveButton({ save }: { save: () => Promise<unknown> }) {
  const mutation = useApiMutation(save);
  return (
    <>
      <FormProblem error={mutation.error} title="Choose another name" testId="save-problem" />
      <Button
        testId="save"
        onPress={() => {
          mutation.mutate({});
        }}
      >
        Save
      </Button>
      {mutation.error ? <ProblemView error={mutation.error} onRetry={vi.fn()} /> : null}
    </>
  );
}

async function save(answer: () => Promise<Response>) {
  const watch = createAppVersionWatch('2026.3.0');
  const refreshApp = vi.fn();
  const send = createApiFetch({
    baseUrl: 'http://localhost',
    fetch: answer,
  });
  render(
    <ShellProvider
      config={parseRuntimeConfig({ apiBaseUrl: '/api' })}
      auth={false}
      queryClient={createShellQueryClient()}
      navigate={vi.fn()}
      versionWatch={watch}
      refreshApp={refreshApp}
      telemetry={vi.fn()}
    >
      <SaveButton save={() => send('/names')} />
    </ShellProvider>,
  );
  await userEvent.click(screen.getByTestId('save'));
  return { refreshApp, inForm: await screen.findByTestId('save-problem') };
}

describe('A call that fails while the server runs another version', () => {
  it('says the page is out of date instead of the normal error, in a form and on a page', async () => {
    const { inForm } = await save(() => Promise.resolve(failedBy('2026.3.1')));

    for (const problem of [inForm, screen.getByTestId('problem')]) {
      expect(problem).toHaveTextContent('This page is out of date');
      expect(problem).toHaveTextContent('Copy your work and refresh.');
      expect(problem).not.toHaveTextContent('The name is taken.');
      expect(problem).not.toHaveTextContent('Choose another name');
    }
    expect(screen.queryByTestId('problem-retry')).not.toBeInTheDocument();
  });

  it('refreshes only when the user asks', async () => {
    const { refreshApp } = await save(() => Promise.resolve(failedBy('2026.3.1')));
    expect(refreshApp).not.toHaveBeenCalled();

    await userEvent.click(screen.getByTestId('save-problem-refresh'));

    expect(refreshApp).toHaveBeenCalledTimes(1);
  });

  it('changes nothing while the versions are equal', async () => {
    const { inForm } = await save(() => Promise.resolve(failedBy('2026.3.0')));

    expect(inForm).toHaveTextContent('The name is taken.');
    expect(screen.getByTestId('problem')).toHaveTextContent('The name is taken.');
  });

  it('leaves an ended session to the session-expired dialog', async () => {
    const { inForm } = await save(() => Promise.resolve(failedBy('2026.3.1', 401)));

    expect(inForm).not.toHaveTextContent('This page is out of date');
  });

  it('leaves a network failure alone: no server answered', async () => {
    const { inForm } = await save(() => Promise.reject(new TypeError('Failed to fetch')));

    expect(inForm).toHaveTextContent('The server cannot be reached.');
  });
});

const orderQuery = { queryKey: ['order'], queryFn: () => appFetch<{ title: string }>('/order') };

function LoadingPage() {
  return <p>{useQuery(orderQuery).data?.title}</p>;
}

function SuspendingPage() {
  return <p>{useSuspenseQuery(orderQuery).data.title}</p>;
}

function openOrder(
  route: { component: () => ReactNode; loader?: () => Promise<unknown> },
  version: string,
) {
  configureApi({
    baseUrl: 'http://localhost',
    fetch: () => Promise.resolve(failedBy(version, 404)),
  });
  const queryClient = createShellQueryClient();
  const router = createAppRouter(
    rootRoute.addChildren([
      createRoute({ getParentRoute: () => rootRoute, path: 'order', ...route }),
    ]),
    queryClient,
    { history: createMemoryHistory({ initialEntries: ['/order'] }) },
  );
  render(
    <ShellProvider
      config={parseRuntimeConfig({ apiBaseUrl: '/api' })}
      auth={false}
      queryClient={queryClient}
      navigate={vi.fn()}
      versionWatch={createAppVersionWatch('2026.3.0')}
      telemetry={vi.fn()}
    >
      <RouterProvider router={router} />
    </ShellProvider>,
  );
}

describe('A page whose data another version does not know (404)', () => {
  const pages = [
    ['query', { component: LoadingPage }],
    ['suspense query', { component: SuspendingPage }],
    ['loader', { component: () => null, loader: () => appFetch('/order') }],
  ] as const;

  it.each(pages)('says the page is out of date instead of not found (%s)', async (_, route) => {
    openOrder(route, '2026.3.1');

    expect(await screen.findByTestId('problem')).toHaveTextContent('This page is out of date');
    expect(screen.queryByTestId('page-not-found')).not.toBeInTheDocument();
  });

  it.each(pages)('is not found while the versions are equal (%s)', async (_, route) => {
    openOrder(route, '2026.3.0');

    expect(await screen.findByTestId('page-not-found')).toBeInTheDocument();
  });
});

describe('The app version watch and a failed call', () => {
  it('never calls a local build out of date', () => {
    const watch = createAppVersionWatch(undefined);

    expect(watch.isOutOfDate(new ApiProblem(409, {}, { response: failedBy('2026.3.1') }))).toBe(
      false,
    );
  });
});
