import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { act, renderHook } from '@testing-library/react';
import type { ReactNode } from 'react';
import { describe, expect, it } from 'vitest';
import { createApiFetch, useApiMutation, type ApiMutationOptions } from '../src/index.js';
import { fakeFetch } from './fake-fetch.js';

interface Order {
  seats: string[];
}
type Answers = Parameters<typeof fakeFetch>[0][string];

const placed = { status: 201, body: { orderId: 'o1' } };
const lost = () => {
  throw new TypeError('Failed to fetch');
};
const problem = (status: number, code?: string) => ({ status, body: { status, code } });

function setup(answers: Answers, options?: ApiMutationOptions<unknown, Order>) {
  const { fetch, calls } = fakeFetch({
    'POST /api/a/orders': answers,
    'POST /api/b/orders': answers,
  });
  const apiFetch = createApiFetch({ baseUrl: 'https://app.test/api', fetch });
  const queryClient = new QueryClient();
  const { result, rerender } = renderHook(
    ({ shop }) =>
      useApiMutation<unknown, Order>(
        (order, init) =>
          apiFetch(`/${shop}/orders`, { ...init, method: 'POST', body: JSON.stringify(order) }),
        options,
      ),
    {
      initialProps: { shop: 'a' },
      wrapper: ({ children }: { children: ReactNode }) => (
        <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
      ),
    },
  );
  return {
    // A press of the button: the form builds a new object every time.
    press: (...seats: string[]) =>
      act(() => result.current.mutateAsync({ seats }).catch(() => undefined)),
    send: (order: Order) => act(() => result.current.mutateAsync(order).catch(() => undefined)),
    open: (shop: string) => {
      rerender({ shop });
    },
    keys: () => calls.map((c) => c.headers.get('Idempotency-Key')),
  };
}

describe('Pressing again after a failed save', () => {
  it.each([
    ['the answer was lost', lost],
    ['a proxy answered 504', problem(504)],
    ['the request timed out (408)', problem(408)],
    ['the first call still runs', problem(409, 'idempotency.in-flight')],
  ])('is the same attempt when %s', async (_, answer) => {
    const { press, keys } = setup([answer, answer, placed]);
    await press('A1');
    await press('A1');
    await press('A1');
    const [first, second, third] = keys();
    expect(first).toBeTruthy();
    expect(second).toBe(first);
    expect(third).toBe(first);
  });

  it.each([
    ['the session had expired (401)', problem(401)],
    ['there were too many requests (429)', problem(429)],
  ])('is the same attempt when the answer was lost and then %s', async (_, answer) => {
    const { press, keys } = setup([lost, answer, placed]);
    await press('A1');
    await press('A1');
    await press('A1');
    expect(new Set(keys()).size).toBe(1);
  });

  it('is the same attempt when another request got a 401 in between', async () => {
    const { press, keys } = setup([lost, problem(401), placed]);
    await press('A1');
    await press('A1', 'A2');
    await press('A1');
    expect(keys()[1]).not.toBe(keys()[0]);
    expect(keys()[2]).toBe(keys()[0]);
  });

  it('is the same attempt when the connection broke while reading the answer', async () => {
    const broken = () =>
      new Response(
        new ReadableStream({
          start: (controller) => {
            controller.error(new TypeError('network error'));
          },
        }),
        { status: 201, headers: { 'content-type': 'application/json' } },
      );
    const { press, keys } = setup([broken, placed]);
    await press('A1');
    await press('A1');
    expect(keys()[1]).toBe(keys()[0]);
  });

  it.each([
    ['the server answered 409', problem(409, 'seats.unavailable')],
    ['the server answered 422', problem(422, 'orders.too-many-seats')],
  ])('is a new attempt when %s', async (_, answer) => {
    const { press, keys } = setup([answer, placed]);
    await press('A1');
    await press('A1');
    expect(keys()[1]).not.toBe(keys()[0]);
  });

  it('is a new attempt with changed content, also when it is changed in place', async () => {
    const { send, keys } = setup([lost, lost, placed]);
    const order = { seats: ['A1'] };
    await send(order);
    await send({ seats: ['A1', 'A2'] });
    order.seats.push('A3');
    await send(order);
    expect(new Set(keys()).size).toBe(3);
  });

  it('is a new attempt when the same content goes to another URL', async () => {
    const { press, open, keys } = setup([lost]);
    await press('A1');
    open('b');
    await press('A1');
    expect(keys()[1]).not.toBe(keys()[0]);
  });
});

describe('Pressing again after a successful save', () => {
  it('is a new attempt, also with the same object', async () => {
    const { send, keys } = setup(placed);
    const order = { seats: ['A1'] };
    await send(order);
    await send(order);
    expect(keys()[1]).not.toBe(keys()[0]);
  });

  it('is a new attempt after a lost answer was repeated', async () => {
    const { press, keys } = setup([lost, placed]);
    await press('A1');
    await press('A1');
    await press('A1');
    expect(keys()[1]).toBe(keys()[0]);
    expect(keys()[2]).not.toBe(keys()[0]);
  });
});

describe('Automatic retries of one save', () => {
  it('share one key', async () => {
    const { press, keys } = setup([problem(503), placed], { retry: 1, retryDelay: 0 });
    await press('A1');
    expect(keys()).toHaveLength(2);
    expect(keys()[1]).toBe(keys()[0]);
  });
});
