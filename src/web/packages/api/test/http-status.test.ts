import { describe, expect, it } from 'vitest';

import { httpStatus } from '../src/index.js';

describe('httpStatus', () => {
  it('names the codes by their standard number', () => {
    expect(httpStatus.conflict).toBe(409);
    expect(httpStatus.unauthorized).toBe(401);
    expect(httpStatus.noContent).toBe(204);
  });
});
