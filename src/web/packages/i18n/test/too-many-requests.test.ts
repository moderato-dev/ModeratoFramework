import { afterEach, describe, expect, it, vi } from 'vitest';
import { retryAfterSeconds, tooManyRequestsText } from '../src/index.js';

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
    const headers = new Headers(header === undefined ? {} : { 'Retry-After': header });
    expect(retryAfterSeconds(new Response(null, { status: 429, headers }))).toBe(seconds);
  });

  it.each([
    ['en', 42, 'Too many requests. Wait 42 seconds and try again.'],
    ['en', 1, 'Too many requests. Wait 2 seconds and try again.'],
    ['en', 91, 'Too many requests. Wait 2 minutes and try again.'],
    ['en', undefined, 'Too many requests. Wait a moment and try again.'],
    ['nl-BE', 42, 'Te veel aanvragen. Wacht 42 seconden en probeer het opnieuw.'],
    ['fr', 42, 'Too many requests. Wait 42 seconds and try again.'],
  ])('says in %s when to try again after %s seconds', (language, seconds, text) => {
    expect(tooManyRequestsText(language, seconds)).toBe(text);
  });
});
