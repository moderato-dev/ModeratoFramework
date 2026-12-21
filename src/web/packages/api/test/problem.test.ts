import { describe, expect, it } from 'vitest';
import { ApiProblem, isBusinessProblem, problemText } from '../src/index.js';

const validation = new ApiProblem(400, { status: 400, errors: { Name: ['Enter a name.'] } });
const conflict = new ApiProblem(409, { status: 409, detail: 'The order is already paid.' });

describe('problemText', () => {
  it('is the translated detail of a business problem', () => {
    expect(problemText(conflict, 'Failed')).toBe('The order is already paid.');
  });

  it('is the fallback for a problem without detail, a server error or anything else', () => {
    expect(problemText(validation, 'Failed')).toBe('Failed');
    expect(problemText(new ApiProblem(500, { status: 500, detail: 'secret' }), 'Failed')).toBe(
      'Failed',
    );
    expect(problemText(new Error('boom'), 'Failed')).toBe('Failed');
  });
});

describe('isBusinessProblem', () => {
  it('is false for field validation (shown at the fields)', () => {
    expect(isBusinessProblem(validation)).toBe(false);
  });

  it('is true for any other problem or error (shown as a message)', () => {
    expect(isBusinessProblem(conflict)).toBe(true);
    expect(isBusinessProblem(ApiProblem.network(new TypeError('offline')))).toBe(true);
    expect(isBusinessProblem(new Error('boom'))).toBe(true);
  });
});
