import { QueryClient, QueryClientProvider, useQuery } from '@tanstack/react-query';
import { act, renderHook, waitFor } from '@testing-library/react';
import type { ReactNode } from 'react';
import { describe, expect, it } from 'vitest';
import { createApi, etagOf, queryScope, useApiMutation, type ApiProblem } from '../src/index.js';
import type { paths } from './generated/banking.gen.js';
import { fakeFetch } from './fake-fetch.js';

const account = { accountId: 'a1', name: 'Checking', balance: 10, version: 7 };
const page = { items: [account], page: 1, pageSize: 25, totalItems: 1, totalPages: 1 };

function setup(routes: Parameters<typeof fakeFetch>[0]) {
  const { fetch, calls } = fakeFetch(routes);
  const api = createApi<paths>({ baseUrl: 'https://app.test/api', fetch });
  const accounts = queryScope(api, 'accounts');
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const wrapper = ({ children }: { children: ReactNode }) => (
    <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
  );
  return { api, accounts, queryClient, wrapper, calls };
}

describe('queryScope', () => {
  it('builds keys under the feature scope: all, then name, then the call parameters', () => {
    const { accounts } = setup({});
    expect(accounts.all()).toEqual(['accounts']);
    expect(
      accounts.get('detail', '/banking/accounts/{accountId}', { params: { path: { accountId: 'a1' } } }).queryKey,
    ).toEqual(['accounts', 'detail', { params: { path: { accountId: 'a1' } } }]);
    expect(accounts.get('list', '/banking/accounts').queryKey).toEqual(['accounts', 'list']);
  });

  it('gives queryOptions whose data is typed and keeps the ETag through the query cache', async () => {
    const { accounts, wrapper } = setup({
      'GET /api/banking/accounts/a1': { body: account, headers: { ETag: '"7"' } },
    });
    const { result } = renderHook(
      () =>
        useQuery(accounts.get('detail', '/banking/accounts/{accountId}', { params: { path: { accountId: 'a1' } } })),
      { wrapper },
    );
    await waitFor(() => {
      expect(result.current.isSuccess).toBe(true);
    });
    expect(result.current.data?.name).toBe('Checking');
    expect(etagOf(result.current.data)).toBe('"7"');
  });

  it('runs QUERY operations as queries', async () => {
    const { accounts, wrapper, calls } = setup({
      'QUERY /api/banking/customers/eligible-for-account': { body: { ...page, items: ['Jan'] } },
    });
    const { result } = renderHook(
      () =>
        useQuery(accounts.query('eligible', '/banking/customers/eligible-for-account', { body: { search: 'Jan' } })),
      { wrapper },
    );
    await waitFor(() => {
      expect(result.current.data?.items).toEqual(['Jan']);
    });
    expect(calls[0]?.method).toBe('QUERY');
  });

  it('puts the ApiProblem in error', async () => {
    const { accounts, wrapper } = setup({
      'GET /api/banking/accounts/a1': {
        status: 404,
        body: { status: 404, code: 'accounts.not-found', detail: 'Not found.' },
      },
    });
    const { result } = renderHook(
      () =>
        useQuery(accounts.get('detail', '/banking/accounts/{accountId}', { params: { path: { accountId: 'a1' } } })),
      { wrapper },
    );
    await waitFor(() => {
      expect(result.current.isError).toBe(true);
    });
    expect((result.current.error as ApiProblem).code).toBe('accounts.not-found');
  });
});

describe('useApiMutation', () => {
  it('invalidates the related keys after success', async () => {
    const { api, accounts, wrapper, queryClient } = setup({
      'GET /api/banking/accounts': { body: page },
      'POST /api/banking/customers/42/accounts': { status: 201, body: account },
    });
    const list = accounts.get('list', '/banking/accounts');
    await queryClient.query(list);
    const { result } = renderHook(
      () => useApiMutation(api, 'post', '/banking/customers/{customerId}/accounts', { invalidates: [accounts.all()] }),
      { wrapper },
    );

    await act(() => result.current.mutateAsync({ params: { path: { customerId: 42 } }, body: { name: 'Holiday' } }));

    expect(queryClient.getQueryState(list.queryKey)?.isInvalidated).toBe(true);
  });

  it('keeps one Idempotency-Key for the retries of one mutate call, a new one for the next call', async () => {
    const { api, wrapper, calls } = setup({
      'POST /api/banking/customers/42/accounts': [
        { status: 503, body: { status: 503 } },
        { status: 201, body: account },
      ],
    });
    const { result } = renderHook(
      () => useApiMutation(api, 'post', '/banking/customers/{customerId}/accounts', { retry: 1, retryDelay: 0 }),
      { wrapper },
    );

    await act(() => result.current.mutateAsync({ params: { path: { customerId: 42 } }, body: { name: 'Holiday' } }));
    await act(() => result.current.mutateAsync({ params: { path: { customerId: 42 } }, body: { name: 'Holiday' } }));

    const keys = calls.map((c) => c.headers.get('Idempotency-Key'));
    expect(keys).toHaveLength(3);
    expect(keys[1]).toBe(keys[0]);
    expect(keys[2]).not.toBe(keys[0]);
  });

  it('stores the returned data under a key, ETag included', async () => {
    const { api, accounts, wrapper, queryClient } = setup({
      'PUT /api/banking/accounts/a1': { body: { ...account, name: 'Savings', version: 8 }, headers: { ETag: '"8"' } },
    });
    const detail = accounts.get('detail', '/banking/accounts/{accountId}', { params: { path: { accountId: 'a1' } } });
    const { result } = renderHook(
      () => useApiMutation(api, 'put', '/banking/accounts/{accountId}', { setData: () => detail.queryKey }),
      { wrapper },
    );

    await act(() =>
      result.current.mutateAsync({ params: { path: { accountId: 'a1' } }, body: { name: 'Savings' }, ifMatch: 7 }),
    );

    const cached = queryClient.getQueryData(detail.queryKey);
    expect(cached?.name).toBe('Savings');
    expect(etagOf(cached)).toBe('"8"');
  });
});
