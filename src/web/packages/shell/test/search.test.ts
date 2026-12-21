import { describe, expect, it } from 'vitest';
import { defineSearch, listSearch, searchParam, stripDefaults } from '../src/search.js';

describe('URL search state', () => {
  const schema = listSearch(['name', 'balance'], { sort: 'name' });
  const validate = defineSearch(schema);

  it('reads typed values from the URL', () => {
    expect(
      validate({ page: '3', pageSize: 50, q: ' ada ', sort: 'balance', direction: 'descending' }),
    ).toEqual({
      page: 3,
      pageSize: 50,
      q: 'ada',
      sort: 'balance',
      direction: 'descending',
    });
  });

  it('falls back to defaults for missing or hand-edited values', () => {
    expect(validate({ page: '-1', pageSize: '1000', sort: 'password', direction: 'up' })).toEqual({
      page: 1,
      pageSize: 25,
      q: '',
      sort: 'name',
      direction: 'ascending',
    });
  });

  it('leaves defaults out of the URL', () => {
    expect(stripDefaults(schema, { page: 1, pageSize: 25, q: 'ada', sort: 'balance' })).toEqual({
      q: 'ada',
      sort: 'balance',
    });
  });

  it('supports optional filters', () => {
    const status = defineSearch({ status: searchParam.optionalOneOf(['open', 'closed']) });
    expect(status({ status: 'open' })).toEqual({ status: 'open' });
    expect(status({ status: 'x' })).toEqual({ status: undefined });
  });

  it('rejects non-integers', () => {
    expect(defineSearch({ page: searchParam.integer({ default: 1 }) })({ page: '2.5' })).toEqual({
      page: 1,
    });
  });
});
