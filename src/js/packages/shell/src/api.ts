import { createApi, isApiProblem, type Api, type ApiOptions } from '@moderato-dev/api';
import { QueryClient } from '@tanstack/react-query';

let options: ApiOptions | undefined;
let client: Api<object> | undefined;

/** Called once by `startApp` with the runtime config; tests call it with a fake fetch. */
export function configureApi(next: ApiOptions): void {
  options = next;
  client = undefined;
}

/**
 * The app's one API client, typed with a feature's generated `paths`. Safe to call at module level
 * (`queryScope(appApi<paths>(), 'accounts')`): the client is created on first use, after startup.
 */
export function appApi<Paths extends object>(): Api<Paths> {
  const target = (): Api<object> => {
    if (!options) throw new Error('The API is not configured yet: call configureApi (startApp does).');
    client ??= createApi<object>(options);
    return client;
  };
  return new Proxy({} as Api<Paths>, { get: (_, key) => Reflect.get(target(), key) as unknown });
}

/** Retries only what a retry can fix (network, 5xx), twice; 4xx answers are final. */
export function shouldRetry(failureCount: number, error: unknown): boolean {
  return failureCount < 2 && isApiProblem(error) && (error.kind === 'network' || error.kind === 'server');
}

export function createShellQueryClient(): QueryClient {
  return new QueryClient({ defaultOptions: { queries: { retry: shouldRetry }, mutations: { retry: false } } });
}
