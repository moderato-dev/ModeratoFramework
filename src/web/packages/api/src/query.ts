import {
  queryOptions,
  useMutation,
  useQueryClient,
  type QueryKey,
  type UseMutationOptions,
  type UseMutationResult,
} from '@tanstack/react-query';
import type { ApiRequestInit } from './fetch.js';
import type { ApiProblem } from './problem.js';

/** One Idempotency-Key per `mutate` call: TanStack Query retries with the same variables object. */
const idempotencyKeys = new WeakMap<object, string>();
function keyFor(variables: object): string {
  let key = idempotencyKeys.get(variables);
  if (!key) {
    key = crypto.randomUUID();
    idempotencyKeys.set(variables, key);
  }
  return key;
}

/**
 * The query key factory of a feature: keys `[scope]`, `[scope, name]`, `[scope, name, ...keyArgs]`.
 * `queryOptions` takes a generated function (GET or QUERY) and returns TanStack `queryOptions`
 * (`keyArgs` = every argument that changes the result, `[]` for none: one cache entry per distinct value; typed data, `ApiProblem` error); spread to override (`staleTime`).
 */
export function queryScope<const Scope extends string>(scope: Scope) {
  return {
    /** `[scope]`: invalidate everything of the feature. */
    all: () => [scope] as const,
    /** `[scope, ...parts]`: a narrower prefix (`key('list')`). */
    key: <const Parts extends readonly unknown[]>(...parts: Parts) => [scope, ...parts] as const,
    /** `fn` receives the request init (with the abort `signal`) and passes it on to the generated function. */
    queryOptions: <Data>(
      name: string,
      fn: (init: { signal: AbortSignal }) => Promise<Data>,
      keyArgs: readonly unknown[],
    ) =>
      queryOptions<Data, ApiProblem, Data>({
        queryKey: [scope, name, ...keyArgs],
        queryFn: ({ signal }) => fn({ signal }),
      }),
  };
}

export interface ApiMutationOptions<Data, Variables> extends Omit<
  UseMutationOptions<Data, ApiProblem, Variables>,
  'mutationFn'
> {
  /** Keys to invalidate after success (prefixes: `accounts.all()`). */
  invalidates?: readonly QueryKey[] | ((data: Data, variables: Variables) => readonly QueryKey[]);
  /** Key to store the returned data under (detail after an update). */
  setData?: (data: Data, variables: Variables) => QueryKey | undefined;
}

/**
 * A mutation on one generated function: `fn(variables, init)` gets the `Idempotency-Key` in `init`,
 * one per variables object (kept across retries and re-submits of the same `mutate` variables).
 * Pass a new variables object per intended action and never change it in place: the key belongs to the object
 * (reusing it replays the first response, changing it in place gets a 422).
 * `ApiProblem` errors, invalidation of related keys.
 */
export function useApiMutation<Data, Variables extends object>(
  fn: (variables: Variables, init: ApiRequestInit) => Promise<Data>,
  options: ApiMutationOptions<Data, Variables> = {},
): UseMutationResult<Data, ApiProblem, Variables> {
  const queryClient = useQueryClient();
  const { invalidates, setData, onSuccess, ...rest } = options;
  return useMutation<Data, ApiProblem, Variables>({
    ...rest,
    mutationFn: (variables) => fn(variables, { idempotencyKey: keyFor(variables) }),
    onSuccess: async (data, variables, onMutateResult, context) => {
      const target = setData?.(data, variables);
      if (target) queryClient.setQueryData(target, data);
      const list = typeof invalidates === 'function' ? invalidates(data, variables) : (invalidates ?? []);
      await Promise.all(list.map((queryKey) => queryClient.invalidateQueries({ queryKey })));
      await onSuccess?.(data, variables, onMutateResult, context);
    },
  });
}
