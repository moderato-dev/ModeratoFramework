import {
  createApiFetch,
  isApiProblem,
  type ApiFetch,
  type ApiFetchOptions,
} from '@moderato-dev/api';
import { QueryClient } from '@tanstack/react-query';

let options: ApiFetchOptions | undefined;
let client: ApiFetch | undefined;

/** Called once by `startApp` with the runtime config; tests call it with a fake fetch. */
export function configureApi(next: ApiFetchOptions): void {
  options = next;
  client = undefined;
}

/**
 * The app's one `apiFetch` (CSRF, traceparent, 401 → login): the mutator of the generated client. Safe to import
 * at module level: the instance is created on first call, after startup.
 */
export const appFetch: ApiFetch = (url, init) => {
  if (!options) {
    throw new Error('The API is not configured yet: call configureApi (startApp does).');
  }
  client ??= createApiFetch(options);
  return client(url, init);
};

/** The full address of an API path, for a link or an image: `apiUrl(getDownloadFloorplanUrl(id))`. */
export function apiUrl(path: string): string {
  if (!options) {
    throw new Error('The API is not configured yet: call configureApi (startApp does).');
  }
  return options.baseUrl.replace(/\/$/, '') + path;
}

/** Retries only what a retry can fix at once (network, 5xx), twice; 4xx answers are final. */
export function shouldRetry(failureCount: number, error: unknown): boolean {
  return (
    failureCount < 2 &&
    isApiProblem(error) &&
    !error.isRateLimited &&
    (error.kind === 'network' || error.kind === 'server')
  );
}

// A query that failed without any data goes to the page's error boundary; a 401 waits for the session-expired dialog.
const hasNothingToShow = (error: unknown, query: { state: { data: unknown } }): boolean =>
  query.state.data === undefined && !(isApiProblem(error) && error.kind === 'unauthorized');

export function createShellQueryClient(): QueryClient {
  return new QueryClient({
    defaultOptions: {
      queries: { retry: shouldRetry, throwOnError: hasNothingToShow },
      mutations: { retry: false },
    },
  });
}
