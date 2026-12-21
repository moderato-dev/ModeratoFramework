import { defaultPageSize, maxPageSize } from '@moderato-dev/api';

/**
 * URL state: typed, validated search params for TanStack Router's `validateSearch`.
 * Invalid or missing values fall back to defaults, so a hand-edited URL never breaks a page,
 * and defaults are left out of the URL (`stripDefaults`) to keep links short.
 */
export interface SearchParam<T> {
  parse(raw: unknown): T;
  readonly defaultValue: T;
}

const fromRaw = (raw: unknown): string | undefined =>
  typeof raw === 'string' ? raw : typeof raw === 'number' ? String(raw) : undefined;

export const searchParam = {
  integer(options: { default: number; min?: number; max?: number }): SearchParam<number> {
    const { min = Number.MIN_SAFE_INTEGER, max = Number.MAX_SAFE_INTEGER } = options;
    return {
      defaultValue: options.default,
      parse(raw) {
        const n = Number(fromRaw(raw));
        return Number.isInteger(n) && n >= min && n <= max ? n : options.default;
      },
    };
  },
  text(defaultValue = ''): SearchParam<string> {
    return { defaultValue, parse: (raw) => fromRaw(raw)?.trim() ?? defaultValue };
  },
  oneOf<const T extends string>(values: readonly T[], defaultValue: NoInfer<T>): SearchParam<T> {
    return {
      defaultValue,
      parse: (raw) => ((values as readonly unknown[]).includes(raw) ? (raw as T) : defaultValue),
    };
  },
  optionalOneOf<const T extends string>(values: readonly T[]): SearchParam<T | undefined> {
    return {
      defaultValue: undefined,
      parse: (raw) => ((values as readonly unknown[]).includes(raw) ? (raw as T) : undefined),
    };
  },
};

export type SearchOf<S extends Record<string, SearchParam<unknown>>> = {
  [K in keyof S]: S[K] extends SearchParam<infer T> ? T : never;
};

/** Builds a `validateSearch` function from a schema of params. */
export function defineSearch<S extends Record<string, SearchParam<unknown>>>(
  schema: S,
): (raw: Record<string, unknown>) => SearchOf<S> {
  return (raw) =>
    Object.fromEntries(
      Object.entries(schema).map(([key, param]) => [key, param.parse(raw[key])]),
    ) as SearchOf<S>;
}

/** Removes values equal to their default, for `search` middlewares or `navigate({ search })`. */
export function stripDefaults<S extends Record<string, SearchParam<unknown>>>(
  schema: S,
  search: Partial<SearchOf<S>>,
): Partial<SearchOf<S>> {
  return Object.fromEntries(
    Object.entries(search).filter(
      ([key, value]) => value !== undefined && schema[key]?.defaultValue !== value,
    ),
  ) as Partial<SearchOf<S>>;
}

/** The usual list page: page, page size (within the API's limits), free-text query, sort column and direction. */
export function listSearch<const C extends string>(
  sortColumns: readonly C[],
  defaults: { sort: NoInfer<C>; direction?: 'ascending' | 'descending'; pageSize?: number },
) {
  return {
    page: searchParam.integer({ default: 1, min: 1 }),
    pageSize: searchParam.integer({
      default: defaults.pageSize ?? defaultPageSize,
      min: 1,
      max: maxPageSize,
    }),
    q: searchParam.text(),
    sort: searchParam.oneOf(sortColumns, defaults.sort),
    direction: searchParam.oneOf(
      ['ascending', 'descending'] as const,
      defaults.direction ?? 'ascending',
    ),
  };
}
