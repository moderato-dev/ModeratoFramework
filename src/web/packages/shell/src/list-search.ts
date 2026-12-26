import { defaultPageSize, maxPageSize } from '@moderato-dev/api';
import type { SortDirection } from '@moderato-dev/ui-contracts';
import { stripSearchParams } from '@tanstack/react-router';
import { z } from 'zod/mini';

// Every field falls back to its default (`z.catch`): a hand-edited URL never breaks the page (ADR-0056).
const page = z.catch(z.coerce.number().check(z.int(), z.minimum(1)), 1);

const pageSize = (fallback: number) =>
  z.catch(z.coerce.number().check(z.int(), z.minimum(1), z.maximum(maxPageSize)), fallback);

// The router parses `?q=123` as a number: accept it as text.
const text = z.catch(
  z.pipe(
    z.union([z.string(), z.number()]),
    z.transform((value) => String(value).trim()),
  ),
  '',
);

type FilterShape = Record<string, z.core.$ZodType>;
// eslint-disable-next-line @typescript-eslint/no-generated-empty-object-type -- intended: no extra filters
type NoFilters = Record<never, never>;

type Filters<F extends FilterShape> = {
  [K in keyof F]: z.ZodMiniCatch<z.ZodMiniOptional<F[K]>>;
};

const optionalFilters = <F extends FilterShape>(filters: F): Filters<F> =>
  Object.fromEntries(
    Object.entries(filters).map(([key, schema]) => [key, z.catch(z.optional(schema), undefined)]),
  ) as Filters<F>;

export interface ListSearchOptions<F extends FilterShape> {
  pageSize?: number;
  /** Extra filters (e.g. `{ status: z.enum(['open', 'closed']) }`): optional, an invalid value is dropped. */
  filters?: F;
}

export interface SortedListSearchOptions<
  C extends string,
  F extends FilterShape,
> extends ListSearchOptions<F> {
  sort: NoInfer<C>;
  direction?: SortDirection;
}

/** A list without sorting (cards, search results): page, pageSize, q and the filters. */
export function listSearch<const F extends FilterShape = NoFilters>(
  options?: ListSearchOptions<F>,
): ReturnType<typeof unsortedSchema<F>>;
/** A sortable list: also `sort` (one of `sortColumns`) and `direction`. */
export function listSearch<const C extends string, const F extends FilterShape = NoFilters>(
  sortColumns: readonly [C, ...C[]],
  options: SortedListSearchOptions<C, F>,
): ReturnType<typeof sortedSchema<C, F>>;
export function listSearch(
  first?: readonly string[] | ListSearchOptions<FilterShape>,
  second?: SortedListSearchOptions<string, FilterShape>,
) {
  return Array.isArray(first)
    ? sortedSchema(
        first as unknown as readonly [string, ...string[]],
        second as SortedListSearchOptions<string, FilterShape>,
      )
    : unsortedSchema((first ?? {}) as ListSearchOptions<FilterShape>);
}

function unsortedSchema<F extends FilterShape>(options: ListSearchOptions<F>) {
  return z.looseObject({
    page,
    pageSize: pageSize(options.pageSize ?? defaultPageSize),
    q: text,
    ...optionalFilters(options.filters ?? ({} as F)),
  });
}

function sortedSchema<C extends string, F extends FilterShape>(
  sortColumns: readonly [C, ...C[]],
  options: SortedListSearchOptions<C, F>,
) {
  return z.looseObject({
    page,
    pageSize: pageSize(options.pageSize ?? defaultPageSize),
    q: text,
    sort: z.catch(z.enum(sortColumns as unknown as [C, ...C[]]), options.sort),
    direction: z.catch(z.enum(['ascending', 'descending']), options.direction ?? 'ascending'),
    ...optionalFilters(options.filters ?? ({} as F)),
  });
}

/** The defaults of a `listSearch` schema, for `stripSearchParams` (the router leaves them out of the URL). */
export function listDefaults<S extends z.ZodMiniType>(schema: S): Partial<z.output<S>> {
  const defaults = schema.parse({}) as Record<string, unknown>;
  return Object.fromEntries(
    Object.entries(defaults).filter(([, value]) => value !== undefined),
  ) as Partial<z.output<S>>;
}

/**
 * A list route's URL state in one spread: `createRoute({ path, ...urlState(listSearch()), component })` validates
 * the search params with the schema and leaves the defaults out of the URL.
 */
export function urlState<S extends z.ZodMiniType>(schema: S) {
  return {
    validateSearch: schema,
    search: {
      // `any`: the router types the middleware by the route's own search, which this helper cannot know.
      // eslint-disable-next-line @typescript-eslint/no-explicit-any
      middlewares: [stripSearchParams<any, any>(listDefaults(schema))],
    },
  };
}
