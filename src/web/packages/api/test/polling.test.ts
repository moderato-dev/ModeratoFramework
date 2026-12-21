import { describe, expect, it } from 'vitest';
import { pollWhile } from '../src/index.js';

const query = <Data>(data: Data | undefined) => ({ state: { data } });

describe('pollWhile', () => {
  const awaitingPayment = pollWhile(
    (order: { state: string } | undefined) => order?.state === 'AwaitingPayment',
    2_000,
  );

  it('refetches every interval while the predicate holds', () => {
    expect(awaitingPayment(query({ state: 'AwaitingPayment' }))).toBe(2_000);
  });

  it('stops polling once the predicate no longer holds or there is no data', () => {
    expect(awaitingPayment(query({ state: 'Paid' }))).toBe(false);
    expect(awaitingPayment(query(undefined))).toBe(false);
  });
});
