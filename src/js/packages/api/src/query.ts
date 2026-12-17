import {
  queryOptions,
  replaceEqualDeep,
  useMutation,
  useQueryClient,
  type QueryKey,
  type UseMutationOptions,
  type UseMutationResult,
} from '@tanstack/react-query';
import { etagOf, withEtag, type Api } from './client.js';
import type { ApiProblem } from './problem.js';
import type { ApiMethod, CallArgs, CallInit, ClientPaths, OperationOf, PathsWith, ResponseData } from './types.js';

/** Structural sharing that keeps the captured ETag (TanStack Query copies plain properties only). */
export function shareKeepingEtag(previous: unknown, next: unknown): unknown {
  return withEtag(replaceEqualDeep(previous, next), etagOf(next));
}

type Cp<Paths> = ClientPaths<Paths>;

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
 * The query key factory of a feature: keys `[scope]`, `[scope, name]`, `[scope, name, init]`.
 * `get`/`query` return `queryOptions` (typed data, `ApiProblem` error); spread to override (`staleTime`).
 */
export function queryScope<Paths, const Scope extends string>(api: Api<Paths>, scope: Scope) {
  const options = <Method extends 'get' | 'query', Path extends PathsWith<Cp<Paths>, Method>>(
    method: Method,
    name: string,
    path: Path,
    init: CallInit<OperationOf<Cp<Paths>, Path, Method>> | undefined,
  ) => {
    type Data = ResponseData<OperationOf<Cp<Paths>, Path, Method>>;
    const queryKey = (init === undefined ? [scope, name] : [scope, name, init]) as readonly unknown[];
    return queryOptions<Data, ApiProblem>({
      queryKey,
      queryFn: ({ signal }) =>
        (api.request as (m: string, p: string, i: object) => Promise<Data>)(method, path, { ...init, signal }),
      structuralSharing: shareKeepingEtag,
    });
  };
  return {
    /** `[scope]`: invalidate everything of the feature. */
    all: () => [scope] as const,
    /** `[scope, ...parts]`: a narrower prefix (`key('list')`). */
    key: <const Parts extends readonly unknown[]>(...parts: Parts) => [scope, ...parts] as const,
    get: <Path extends PathsWith<Cp<Paths>, 'get'>>(
      name: string,
      path: Path,
      ...init: CallArgs<OperationOf<Cp<Paths>, Path, 'get'>>
    ) => options('get', name, path, init[0]),
    /** HTTP `QUERY` search as a query. */
    query: <Path extends PathsWith<Cp<Paths>, 'query'>>(
      name: string,
      path: Path,
      ...init: CallArgs<OperationOf<Cp<Paths>, Path, 'query'>>
    ) => options('query', name, path, init[0]),
  };
}

export interface ApiMutationOptions<Data, Variables> extends Omit<
  UseMutationOptions<Data, ApiProblem, Variables>,
  'mutationFn'
> {
  /** Keys to invalidate after success (prefixes: `accounts.all()`). */
  invalidates?: readonly QueryKey[] | ((data: Data, variables: Variables) => readonly QueryKey[]);
  /** Key to store the returned data under (detail after an update), ETag included. */
  setData?: (data: Data, variables: Variables) => QueryKey | undefined;
}

/**
 * A mutation on one endpoint: typed variables (`params`, `body`, `ifMatch`), `ApiProblem` errors,
 * one `Idempotency-Key` per `mutate` call (kept across retries), invalidation of related keys.
 */
export function useApiMutation<
  Paths,
  Method extends Exclude<ApiMethod, 'get' | 'query'>,
  Path extends PathsWith<Cp<Paths>, Method>,
>(
  api: Api<Paths>,
  method: Method,
  path: Path,
  options: ApiMutationOptions<
    ResponseData<OperationOf<Cp<Paths>, Path, Method>>,
    CallInit<OperationOf<Cp<Paths>, Path, Method>>
  > = {},
): UseMutationResult<
  ResponseData<OperationOf<Cp<Paths>, Path, Method>>,
  ApiProblem,
  CallInit<OperationOf<Cp<Paths>, Path, Method>>
> {
  type Data = ResponseData<OperationOf<Cp<Paths>, Path, Method>>;
  type Variables = CallInit<OperationOf<Cp<Paths>, Path, Method>>;
  const queryClient = useQueryClient();
  const { invalidates, setData, onSuccess, ...rest } = options;
  return useMutation<Data, ApiProblem, Variables>({
    ...rest,
    mutationFn: (variables) =>
      (api.request as (m: string, p: string, i: object) => Promise<Data>)(method, path, {
        ...variables,
        ...(method === 'post' ? { idempotencyKey: variables.idempotencyKey ?? keyFor(variables) } : {}),
      }),
    onSuccess: async (data, variables, onMutateResult, context) => {
      const target = setData?.(data, variables);
      if (target) queryClient.setQueryData(target, data);
      const list = typeof invalidates === 'function' ? invalidates(data, variables) : (invalidates ?? []);
      await Promise.all(list.map((queryKey) => queryClient.invalidateQueries({ queryKey })));
      await onSuccess?.(data, variables, onMutateResult, context);
    },
  });
}
