import { afterEach, describe, expect, it, vi } from 'vitest';
import { ApiProblem } from '../src/index.js';

const limited = (retryAfter?: string) =>
  ApiProblem.from(
    429,
    undefined,
    new Response(null, {
      status: 429,
      headers: retryAfter === undefined ? {} : { 'Retry-After': retryAfter },
    }),
  );

describe('A call over a rate limit', () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  it.each([
    ['42', 42],
    ['0', 1],
    ['Fri, 25 Dec 2026 10:01:30 GMT', 90],
    ['Fri, 25 Dec 2026 09:00:00 GMT', 1],
    ['soon', undefined],
    [undefined, undefined],
  ])('reads Retry-After %s as %s seconds', (header, seconds) => {
    vi.useFakeTimers({ now: new Date('2026-12-25T10:00:00Z') });
    expect(limited(header).isRateLimited).toBe(true);
    expect(limited(header).retryAfterSeconds).toBe(seconds);
  });
});
