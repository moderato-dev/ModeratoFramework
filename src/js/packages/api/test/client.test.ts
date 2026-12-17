// @vitest-environment node
import { describe, expect, it, vi } from 'vitest';
import { ApiProblem, createApi, etagOf } from '../src/index.js';
import type { paths } from './generated/banking.gen.js';
import { fakeFetch } from './fake-fetch.js';

const account = { accountId: 'a1', name: 'Checking', balance: 10, version: 7 };
const baseUrl = 'https://app.test/api';

describe('createApi', () => {
  it('returns the typed data of a successful call', async () => {
    const { fetch, calls } = fakeFetch({ 'GET /api/banking/accounts/a1': { body: account } });
    const api = createApi<paths>({ baseUrl, fetch });

    const data = await api.get('/banking/accounts/{accountId}', { params: { path: { accountId: 'a1' } } });

    expect(data.name).toBe('Checking');
    expect(calls[0]?.url.pathname).toBe('/api/banking/accounts/a1');
  });

  it('sends the CSRF header of the BFF contract on every call', async () => {
    const { fetch, calls } = fakeFetch({
      'GET /api/banking/accounts': { body: { items: [], page: 1, pageSize: 25, totalItems: 0, totalPages: 0 } },
    });
    await createApi<paths>({ baseUrl, fetch }).get('/banking/accounts');
    expect(calls[0]?.headers.get('X-CSRF')).toBe('1');
  });

  it('captures the ETag of a response on the data', async () => {
    const { fetch } = fakeFetch({ 'GET /api/banking/accounts/a1': { body: account, headers: { ETag: '"7"' } } });
    const data = await createApi<paths>({ baseUrl, fetch }).get('/banking/accounts/{accountId}', {
      params: { path: { accountId: 'a1' } },
    });
    expect(etagOf(data)).toBe('"7"');
    expect(Object.keys(data)).not.toContain('etag');
  });

  it('sends If-Match from the ETag of the data being changed', async () => {
    const { fetch, calls } = fakeFetch({
      'GET /api/banking/accounts/a1': { body: account, headers: { ETag: '"7"' } },
      'PUT /api/banking/accounts/a1': { body: { ...account, name: 'Savings', version: 8 }, headers: { ETag: '"8"' } },
    });
    const api = createApi<paths>({ baseUrl, fetch });
    const original = await api.get('/banking/accounts/{accountId}', { params: { path: { accountId: 'a1' } } });

    const updated = await api.put('/banking/accounts/{accountId}', {
      params: { path: { accountId: 'a1' } },
      body: { name: 'Savings' },
      ifMatch: original,
    });

    expect(calls[1]?.headers.get('If-Match')).toBe('"7"');
    expect(etagOf(updated)).toBe('"8"');
  });

  it('formats a version number as a strong ETag for If-Match', async () => {
    const { fetch, calls } = fakeFetch({ 'PUT /api/banking/accounts/a1': { body: account } });
    await createApi<paths>({ baseUrl, fetch }).put('/banking/accounts/{accountId}', {
      params: { path: { accountId: 'a1' } },
      body: { name: 'Savings' },
      ifMatch: 7,
    });
    expect(calls[0]?.headers.get('If-Match')).toBe('"7"');
  });

  it('sends an Idempotency-Key on create calls, a new one per attempt unless given', async () => {
    const { fetch, calls } = fakeFetch({ 'POST /api/banking/customers/42/accounts': { status: 201, body: account } });
    const api = createApi<paths>({ baseUrl, fetch });
    const init = { params: { path: { customerId: 42 } }, body: { name: 'Holiday' } };

    await api.post('/banking/customers/{customerId}/accounts', init);
    await api.post('/banking/customers/{customerId}/accounts', init);
    await api.post('/banking/customers/{customerId}/accounts', { ...init, idempotencyKey: 'fixed' });

    const keys = calls.map((c) => c.headers.get('Idempotency-Key'));
    expect(keys[0]).toMatch(/^[0-9a-f-]{36}$/);
    expect(keys[1]).not.toBe(keys[0]);
    expect(keys[2]).toBe('fixed');
  });

  it('calls QUERY operations with their body', async () => {
    const page = { items: ['Jan'], page: 1, pageSize: 25, totalItems: 1, totalPages: 1 };
    const { fetch, calls } = fakeFetch({ 'QUERY /api/banking/customers/eligible-for-account': { body: page } });

    const data = await createApi<paths>({ baseUrl, fetch }).query('/banking/customers/eligible-for-account', {
      body: { search: 'Jan' },
    });

    expect(calls[0]?.method).toBe('QUERY');
    expect(calls[0]?.body).toEqual({ search: 'Jan' });
    expect(data.items).toEqual(['Jan']);
  });
});

describe('errors as ApiProblem', () => {
  const call = async (answer: Parameters<typeof fakeFetch>[0][string], onProblem = vi.fn()) => {
    const { fetch } = fakeFetch({ 'POST /api/banking/customers/42/accounts': answer });
    const api = createApi<paths>({ baseUrl, fetch, onProblem });
    try {
      await api.post('/banking/customers/{customerId}/accounts', {
        params: { path: { customerId: 42 } },
        body: { name: 'x' },
      });
    } catch (e) {
      return { problem: e as ApiProblem, onProblem };
    }
    throw new Error('expected a problem');
  };

  it('turns a 400 with errors into a validation problem with camelCase field names', async () => {
    const { problem } = await call({
      status: 400,
      body: {
        status: 400,
        title: 'One or more validation errors occurred.',
        errors: { Name: ['Too long.'], 'Holders[1].Email': ['Invalid.'], '$.branch': ['Invalid value.'] },
      },
    });
    expect(problem).toBeInstanceOf(ApiProblem);
    expect(problem.kind).toBe('validation');
    expect(problem.fieldErrors).toEqual({
      name: 'Too long.',
      'holders[1].email': 'Invalid.',
      branch: 'Invalid value.',
    });
  });

  it('turns a 4xx with a code into a business problem with translated detail, code and parameters', async () => {
    const { problem } = await call({
      status: 422,
      body: {
        type: 'https://docs.example.com/errors/accounts.max-reached',
        status: 422,
        detail: 'A customer can have at most 5 accounts.',
        code: 'accounts.max-reached',
        messageKey: 'accounts.max-reached',
        parameters: { actual: 6, maximum: 5 },
        traceId: '00-abc-def-01',
      },
    });
    expect(problem.kind).toBe('business');
    expect(problem.status).toBe(422);
    expect(problem.code).toBe('accounts.max-reached');
    expect(problem.parameters).toEqual({ actual: 6, maximum: 5 });
    expect(problem.message).toBe('A customer can have at most 5 accounts.');
  });

  it.each([
    [409, 'concurrency.conflict'],
    [412, 'concurrency.stale-version'],
  ])('recognises a %i with code %s as a concurrency conflict (reload and retry)', (status, code) => {
    expect(ApiProblem.from(status, { status, code }).isConcurrencyConflict).toBe(true);
  });

  it.each([
    [409, 'orders.already-shipped'],
    [409, undefined],
    [412, undefined],
  ])(
    'does not treat a %i with code %s as a concurrency conflict (a state conflict is a business problem)',
    (status, code) => {
      expect(ApiProblem.from(status, { status, code }).isConcurrencyConflict).toBe(false);
    },
  );

  it('turns a 5xx into a generic server problem that keeps only the traceId', async () => {
    const { problem } = await call({
      status: 500,
      body: { status: 500, title: 'Internal error', traceId: '00-trace-01', detail: 'leak?' },
    });
    expect(problem.kind).toBe('server');
    expect(problem.traceId).toBe('00-trace-01');
    expect(problem.detail).toBeUndefined();
  });

  it('handles a non-JSON error body', async () => {
    const { problem } = await call(
      () => new Response('Bad gateway', { status: 502, headers: { 'content-type': 'text/plain' } }),
    );
    expect(problem.kind).toBe('server');
    expect(problem.status).toBe(502);
  });

  it('reports a network failure as a network problem', async () => {
    const api = createApi<paths>({ baseUrl, fetch: () => Promise.reject(new TypeError('Failed to fetch')) });
    await expect(api.get('/banking/accounts')).rejects.toMatchObject({ kind: 'network', status: 0 });
  });

  it('tells the app about every problem (4xx logging, 401 login redirect)', async () => {
    const { onProblem } = await call({ status: 401, body: { status: 401, title: 'Unauthorized' } });
    expect(onProblem).toHaveBeenCalledWith(
      expect.objectContaining({ status: 401, kind: 'unauthorized' }),
      expect.objectContaining({ method: 'POST' }),
    );
  });

  it('does not report an aborted request as a problem', async () => {
    const onProblem = vi.fn();
    const api = createApi<paths>({
      baseUrl,
      fetch: () => Promise.reject(new DOMException('aborted', 'AbortError')),
      onProblem,
    });
    await expect(api.get('/banking/accounts')).rejects.toThrow('aborted');
    expect(onProblem).not.toHaveBeenCalled();
  });
});
