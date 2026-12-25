import { describe, expect, it } from 'vitest';
import { ApiProblem } from '../src/index.js';

describe('A call over a rate limit', () => {
  it('is known by its status, also from a gateway without a problem body', () => {
    expect(ApiProblem.from(429, undefined).isRateLimited).toBe(true);
  });
});
