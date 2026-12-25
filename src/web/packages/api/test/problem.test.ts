import { describe, expect, it } from 'vitest';
import { ApiProblem } from '../src/index.js';

describe('A call over a rate limit', () => {
  it('is known by its status, also from a gateway without a problem body', () => {
    expect(ApiProblem.from(429, undefined).isRateLimited).toBe(true);
  });
});

describe('The fields a problem names', () => {
  it('carry message key and parameters, by the camelCase name a form uses', () => {
    const tooLong = {
      messageKey: 'validation.too-long',
      parameters: { maximum: 5 },
      detail: 'Long.',
    };
    const problem = ApiProblem.from(400, {
      status: 400,
      errors: { 'Holders[1].Email': ['Long.', 'Wrong.'], Name: ['Own text.'] },
      fieldErrors: [
        { field: 'Holders[1].Email', ...tooLong },
        { field: 'Holders[1].Email', detail: 'Wrong.' },
      ],
    });
    expect(problem.kind).toBe('validation');
    expect(problem.fieldErrors).toEqual({
      'holders[1].email': tooLong,
      name: { detail: 'Own text.' },
    });
  });

  it('leave a business rule a business problem', () => {
    const problem = ApiProblem.from(409, {
      status: 409,
      fieldErrors: [{ field: 'Name', messageKey: 'names.taken', detail: 'Taken.' }],
    });
    expect(problem.kind).toBe('business');
    expect(problem.fieldErrors).toEqual({ name: { messageKey: 'names.taken', detail: 'Taken.' } });
  });
});
