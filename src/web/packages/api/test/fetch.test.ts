import { describe, expect, it, vi } from 'vitest';
import { createApiFetch, ifMatch, isApiProblem, type ApiFetchOptions } from '../src/index.js';
import { fakeFetch } from './fake-fetch.js';

function setup(routes: Parameters<typeof fakeFetch>[0], onProblem?: ApiFetchOptions['onProblem']) {
  const { fetch, calls } = fakeFetch(routes);
  const apiFetch = createApiFetch({
    baseUrl: 'https://app.test/api',
    fetch,
    ...(onProblem ? { onProblem } : {}),
  });
  return { apiFetch, calls };
}

describe('apiFetch', () => {
  it('sends the CSRF header on every call', async () => {
    const { apiFetch, calls } = setup({ 'GET /api/a': { body: {} }, 'PUT /api/a': { body: {} } });
    await apiFetch('/a');
    await apiFetch('/a', { method: 'PUT', body: '{}' });
    expect(calls.map((c) => c.headers.get('X-CSRF'))).toEqual(['1', '1']);
  });

  it('sends a new Idempotency-Key per POST unless one is given', async () => {
    const { apiFetch, calls } = setup({ 'POST /api/a': { status: 201, body: {} } });
    await apiFetch('/a', { method: 'POST', body: '{}' });
    await apiFetch('/a', { method: 'POST', body: '{}' });
    await apiFetch('/a', { method: 'POST', body: '{}', idempotencyKey: 'k1' });
    const keys = calls.map((c) => c.headers.get('Idempotency-Key'));
    expect(keys[0]).toMatch(/^"[0-9a-f-]{36}"$/);
    expect(keys[1]).not.toBe(keys[0]);
    expect(keys[2]).toBe('"k1"');
  });

  it('escapes quotes and backslashes in a given Idempotency-Key', async () => {
    const { apiFetch, calls } = setup({ 'POST /api/a': { body: {} } });
    await apiFetch('/a', { method: 'POST', body: '{}', idempotencyKey: 'a"b\\c' });
    expect(calls[0]?.headers.get('Idempotency-Key')).toBe('"a\\"b\\\\c"');
  });

  it('sends a given Idempotency-Key on a non-POST call, and none on a GET', async () => {
    const { apiFetch, calls } = setup({ 'PUT /api/a': { body: {} }, 'GET /api/a': { body: {} } });
    await apiFetch('/a', { method: 'PUT', body: '{}', idempotencyKey: 'k2' });
    await apiFetch('/a');
    expect(calls[0]?.headers.get('Idempotency-Key')).toBe('"k2"');
    expect(calls[1]?.headers.has('Idempotency-Key')).toBe(false);
  });

  it('tells two files apart when it asks for the key of a request', async () => {
    const { apiFetch } = setup({ 'POST /api/a': { body: {} } });
    const requests: string[] = [];
    const send = (body: Blob) =>
      apiFetch('/a', {
        method: 'POST',
        body,
        idempotencyKey: (request) => {
          requests.push(request);
          return 'k';
        },
      });
    const plan = new Blob(['{}']);
    await send(plan);
    await send(plan);
    await send(new Blob(['{}']));
    expect(requests[1]).toBe(requests[0]);
    expect(requests[2]).not.toBe(requests[0]);
  });

  it('sends the JSON body with its content type', async () => {
    const { apiFetch, calls } = setup({ 'QUERY /api/s': { body: [] } });
    await apiFetch('/s', { method: 'QUERY', body: JSON.stringify({ q: 'x' }) });
    expect(calls[0]?.body).toEqual({ q: 'x' });
    expect(calls[0]?.headers.get('Content-Type')).toBe('application/json');
  });

  it('throws a validation ApiProblem for 400 and reports it', async () => {
    const onProblem = vi.fn();
    const { apiFetch } = setup(
      { 'POST /api/a': { status: 400, body: { status: 400, errors: { Name: ['Required'] } } } },
      onProblem,
    );
    const error = await apiFetch('/a', { method: 'POST', body: '{}' }).catch((e: unknown) => e);
    expect(isApiProblem(error) && error.kind).toBe('validation');
    expect(isApiProblem(error) && error.fieldErrors).toEqual({
      name: { detail: 'Required' },
    });
    expect(onProblem).toHaveBeenCalledOnce();
  });

  it('keeps the response on the problem, so the shell can read its version header', async () => {
    const { apiFetch } = setup({
      'GET /api/a': { status: 409, body: { status: 409 }, headers: { 'X-Version': '2' } },
    });
    const error = await apiFetch('/a').catch((e: unknown) => e);
    expect(isApiProblem(error) && error.response?.headers.get('X-Version')).toBe('2');
  });

  it('throws a business ApiProblem for a 409 with its code', async () => {
    const { apiFetch } = setup({
      'GET /api/a': { status: 409, body: { status: 409, code: 'concurrency.conflict' } },
    });
    const error = await apiFetch('/a').catch((e: unknown) => e);
    expect(isApiProblem(error) && error.isConcurrencyConflict).toBe(true);
  });

  it('throws a network ApiProblem when there is no response', async () => {
    const apiFetch = createApiFetch({
      baseUrl: 'https://app.test/api',
      fetch: () => Promise.reject(new TypeError('offline')),
    });
    const error = await apiFetch('/a').catch((e: unknown) => e);
    expect(isApiProblem(error) && error.kind).toBe('network');
  });

  it('returns undefined for 204', async () => {
    const { apiFetch } = setup({ 'DELETE /api/a': { status: 204 } });
    await expect(apiFetch('/a', { method: 'DELETE' })).resolves.toBeUndefined();
  });

  it('does not report an aborted request as a problem', async () => {
    const onProblem = vi.fn();
    const abort = new DOMException('aborted', 'AbortError');
    const apiFetch = createApiFetch({
      baseUrl: 'https://app.test/api',
      fetch: () => Promise.reject(abort),
      onProblem,
    });
    await expect(apiFetch('/a')).rejects.toBe(abort);
    expect(onProblem).not.toHaveBeenCalled();
  });
});

describe('apiFetch with a body that is not JSON', () => {
  const html = () =>
    new Response('<!doctype html>', { status: 200, headers: { 'content-type': 'text/html' } });

  it('throws a server problem for a 2xx answer that is not JSON', async () => {
    const onProblem = vi.fn();
    const { apiFetch } = setup({ 'GET /api/a': html }, onProblem);
    const error = await apiFetch('/a').catch((e: unknown) => e);
    expect(isApiProblem(error) && error.kind).toBe('server');
    expect(onProblem).toHaveBeenCalledOnce();
  });

  it('throws a server problem for a 2xx JSON content type with an unparsable body', async () => {
    const broken = () =>
      new Response('{', { status: 200, headers: { 'content-type': 'application/json' } });
    const { apiFetch } = setup({ 'GET /api/a': broken });
    const error = await apiFetch('/a').catch((e: unknown) => e);
    expect(isApiProblem(error) && error.kind).toBe('server');
  });

  it('throws a server problem for a 502 with an HTML body', async () => {
    const bad = () =>
      new Response('<html>Bad gateway</html>', {
        status: 502,
        headers: { 'content-type': 'text/html' },
      });
    const { apiFetch } = setup({ 'GET /api/a': bad });
    const error = await apiFetch('/a').catch((e: unknown) => e);
    expect(isApiProblem(error) && error.kind).toBe('server');
    expect(isApiProblem(error) && error.status).toBe(502);
  });
});

describe('apiFetch headers', () => {
  it('keeps an Idempotency-Key header the caller set', async () => {
    const { apiFetch, calls } = setup({ 'POST /api/a': { status: 201, body: {} } });
    await apiFetch('/a', { method: 'POST', body: '{}', headers: { 'Idempotency-Key': 'own' } });
    expect(calls[0]?.headers.get('Idempotency-Key')).toBe('own');
  });
});

describe('ifMatch', () => {
  it('formats the version of the data as a strong ETag', () => {
    expect(ifMatch({ version: 7 })).toEqual({ headers: { 'If-Match': '"7"' } });
  });

  it('accepts a version number', () => {
    expect(ifMatch(3)).toEqual({ headers: { 'If-Match': '"3"' } });
  });
});
