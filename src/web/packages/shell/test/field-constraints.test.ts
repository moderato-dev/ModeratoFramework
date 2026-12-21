import { describe, expect, it } from 'vitest';
import { z } from 'zod/mini';
import { fieldConstraints } from '../src/form.js';

describe('fieldConstraints', () => {
  it('call a field required when it accepts no empty value', () => {
    expect(fieldConstraints(z.string().check(z.minLength(1, 'x'))).isRequired).toBe(true);
    expect(fieldConstraints(z.number('x')).isRequired).toBe(true);
    expect(fieldConstraints(z.literal(true, 'x')).isRequired).toBe(true);
    expect(fieldConstraints(z.string()).isRequired).toBe(false);
    expect(fieldConstraints(z.nullable(z.number())).isRequired).toBe(false);
    expect(fieldConstraints(z.boolean()).isRequired).toBe(false);
  });

  it('read maxLength from the checks, also inside optional and nullable', () => {
    expect(fieldConstraints(z.string().check(z.maxLength(32, 'x'))).maxLength).toBe(32);
    expect(fieldConstraints(z.optional(z.string().check(z.maxLength(8, 'x')))).maxLength).toBe(8);
    expect(fieldConstraints(z.string())).not.toHaveProperty('maxLength');
  });
});
