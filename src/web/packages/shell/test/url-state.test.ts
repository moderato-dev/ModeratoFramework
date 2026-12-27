import { createRoute } from '@tanstack/react-router';
import { describe, expect, expectTypeOf, it } from 'vitest';
import { z } from 'zod/mini';
import { listDefaults, listSearch, rootRoute, urlState } from '../src/index.js';

const search = listSearch(['name'], {
  sort: 'name',
  filters: { status: z.enum(['open', 'closed']) },
});

describe('urlState', () => {
  it('validates with the schema and strips its defaults from the URL', () => {
    const state = urlState(search);

    expect(state.validateSearch).toBe(search);
    expect(state.search.middlewares).toHaveLength(1);
    expect(listDefaults(search)).toMatchObject({ page: 1 });
  });

  it('keeps the search params of the route as strict as the schema', () => {
    const route = createRoute({
      getParentRoute: () => rootRoute,
      path: 'halls',
      ...urlState(search),
    });

    type Search = typeof route.types.searchSchema;
    expectTypeOf<Search['status']>().toEqualTypeOf<'open' | 'closed' | undefined>();
    expectTypeOf<Search['sort']>().toEqualTypeOf<'name'>();
    expect((route.options as { path?: string }).path).toBe('halls');
  });
});
