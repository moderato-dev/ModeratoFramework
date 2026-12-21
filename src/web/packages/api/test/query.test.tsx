import { QueryClient, QueryClientProvider, useQuery } from '@tanstack/react-query';
import { act, renderHook, waitFor } from '@testing-library/react';
import type { ReactNode } from 'react';
import { describe, expect, it } from 'vitest';
import {
  createApiFetch,
  queryScope,
  useApiMutation,
  type ApiProblem,
  type ApiRequestInit,
} from '../src/index.js';
import { fakeFetch } from './fake-fetch.js';

const account = { accountId: 'a1', name: 'Checking', balance: 10, version: 7 };

/** What orval generates for these operations, by hand. */
function setup(routes: Parameters<typeof fakeFetch>[0]) {
  const { fetch, calls } = fakeFetch(routes);
  const apiFetch = createApiFetch({ baseUrl: 'https://app.test/api', fetch });
  const getAccount = (id: string, init?: ApiRequestInit) =>
    apiFetch<typeof account>(`/accounts/${id}`, init);
  const findAccounts = (body: { search: string }, init?: ApiRequestInit) =>
    apiFetch<string[]>('/accounts/search', {
      ...init,
      method: 'QUERY',
      body: JSON.stringify(body),
    });
  const openAccount = (body: { name: string }, init?: ApiRequestInit) =>
    apiFetch<typeof account>('/accounts', { ...init, method: 'POST', body: JSON.stringify(body) });
  const accounts = queryScope('accounts');
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const wrapper = ({ children }: { children: ReactNode }) => (
    <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
  );
  return { getAccount, findAccounts, openAccount, accounts, queryClient, wrapper, calls };
}

describe('queryScope', () => {
  it('builds keys [scope, name, ...keyArgs]', () => {
    const { accounts, getAccount } = setup({});
    expect(accounts.all()).toEqual(['accounts']);
    expect(accounts.key('list')).toEqual(['accounts', 'list']);
    expect(
      accounts.queryOptions('detail', (init) => getAccount('a1', init), ['a1']).queryKey,
    ).toEqual(['accounts', 'detail', 'a1']);
    expect(accounts.queryOptions('list', () => Promise.resolve([]), []).queryKey).toEqual([
      'accounts',
      'list',
    ]);
  });

  it('passes the signal in the request init', async () => {
    const { accounts, wrapper } = setup({});
    let received: AbortSignal | undefined;
    const { result } = renderHook(
      () =>
        useQuery(
          accounts.queryOptions(
            'detail',
            (init) => {
              received = init.signal;
              return Promise.resolve(account);
            },
            ['a1'],
          ),
        ),
      { wrapper },
    );
    await waitFor(() => {
      expect(result.current.isSuccess).toBe(true);
    });
    expect(received).toBeInstanceOf(AbortSignal);
  });

  it('runs a typed GET as a query', async () => {
    const { accounts, getAccount, wrapper } = setup({ 'GET /api/accounts/a1': { body: account } });
    const { result } = renderHook(
      () => useQuery(accounts.queryOptions('detail', (init) => getAccount('a1', init), ['a1'])),
      { wrapper },
    );
    await waitFor(() => {
      expect(result.current.isSuccess).toBe(true);
    });
    expect(result.current.data?.name).toBe('Checking');
  });

  it('runs a QUERY function as a query', async () => {
    const { accounts, findAccounts, wrapper, calls } = setup({
      'QUERY /api/accounts/search': { body: ['Jan'] },
    });
    const { result } = renderHook(
      () =>
        useQuery(
          accounts.queryOptions('search', (init) => findAccounts({ search: 'Jan' }, init), ['Jan']),
        ),
      { wrapper },
    );
    await waitFor(() => {
      expect(result.current.data).toEqual(['Jan']);
    });
    expect(calls[0]?.method).toBe('QUERY');
  });

  it('puts the ApiProblem in error', async () => {
    const { accounts, getAccount, wrapper } = setup({
      'GET /api/accounts/a1': { status: 404, body: { status: 404, code: 'accounts.not-found' } },
    });
    const { result } = renderHook(
      () => useQuery(accounts.queryOptions('detail', (i) => getAccount('a1', i), ['a1'])),
      {
        wrapper,
      },
    );
    await waitFor(() => {
      expect(result.current.isError).toBe(true);
    });
    expect((result.current.error as ApiProblem).code).toBe('accounts.not-found');
  });
});

describe('useApiMutation', () => {
  it('invalidates the related keys after success', async () => {
    const { accounts, getAccount, openAccount, wrapper, queryClient } = setup({
      'GET /api/accounts/a1': { body: account },
      'POST /api/accounts': { status: 201, body: account },
    });
    const detail = accounts.queryOptions('detail', (init) => getAccount('a1', init), ['a1']);
    await queryClient.query(detail);
    const { result } = renderHook(
      () =>
        useApiMutation((v: { name: string }, init) => openAccount(v, init), {
          invalidates: [accounts.all()],
        }),
      { wrapper },
    );

    await act(() => result.current.mutateAsync({ name: 'Holiday' }));

    expect(queryClient.getQueryState(detail.queryKey)?.isInvalidated).toBe(true);
  });

  it('keeps one Idempotency-Key for the retries and re-submits of one mutate call', async () => {
    const { openAccount, wrapper, calls } = setup({
      'POST /api/accounts': [
        { status: 503, body: { status: 503 } },
        { status: 201, body: account },
        { status: 201, body: account },
      ],
    });
    const { result } = renderHook(
      () =>
        useApiMutation((v: { name: string }, init) => openAccount(v, init), {
          retry: 1,
          retryDelay: 0,
        }),
      { wrapper },
    );
    const variables = { name: 'Holiday' };

    await act(() => result.current.mutateAsync(variables));
    await act(() => result.current.mutateAsync(variables));
    await act(() => result.current.mutateAsync({ name: 'Holiday' }));

    const keys = calls.map((c) => c.headers.get('Idempotency-Key'));
    expect(keys).toHaveLength(4);
    expect(keys[1]).toBe(keys[0]);
    expect(keys[2]).toBe(keys[0]);
    expect(keys[3]).not.toBe(keys[0]);
  });

  it('runs mutation options of the scope: the variables are the body, the request init is passed on', async () => {
    const { accounts, openAccount, wrapper, calls, queryClient } = setup({
      'POST /api/accounts': { status: 201, body: account },
    });
    const open = accounts.mutationOptions('openAccount', (body: { name: string }, init) =>
      openAccount(body, init),
    );
    expect(open.mutationKey).toEqual(['accounts', 'openAccount']);
    const detail = accounts.key('detail');
    queryClient.setQueryData(detail, account);
    const { result } = renderHook(() => useApiMutation(open, { invalidates: [accounts.all()] }), {
      wrapper,
    });

    await act(() => result.current.mutateAsync({ name: 'Holiday' }));

    expect(calls[0]?.headers.get('Idempotency-Key')).toBeTruthy();
    expect(queryClient.getQueryState(detail)?.isInvalidated).toBe(true);
  });

  it('stores the returned data under a key', async () => {
    const { accounts, openAccount, wrapper, queryClient } = setup({
      'POST /api/accounts': { status: 201, body: account },
    });
    const key = accounts.key('detail', 'a1');
    const { result } = renderHook(
      () =>
        useApiMutation((v: { name: string }, init) => openAccount(v, init), { setData: () => key }),
      { wrapper },
    );
    await act(() => result.current.mutateAsync({ name: 'x' }));
    expect(queryClient.getQueryData(key)).toEqual(account);
  });
});
