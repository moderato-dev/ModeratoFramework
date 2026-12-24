import type { ApiProblem } from '@moderato-dev/api';

/** The header with the app version on every API response (ADR-0046, `Moderato.ServiceDefaults`). */
export const appVersionHeader = 'Moderato-App-Version';

export interface AppVersionWatchOptions {
  /** The version check's request; any answer with the version header will do. `startApp` passes `fetchAppVersion`. */
  request?: () => Promise<Response>;
  /** Also check at this interval while the tab is visible. Default: only when the user comes back to the tab. */
  checkIntervalMinutes?: number | undefined;
}

/** Compares the version of each API response with the version this frontend was built with. */
export interface AppVersionWatch {
  /** Reads the version header of a response. */
  observe: (response: Response) => void;
  /** `true` once the API answered with another version than the build's. */
  isNewVersionAvailable: () => boolean;
  /** Called once, on the first mismatch; returns the unsubscribe. */
  subscribe: (listener: () => void) => () => void;
  /** Remembers a failed call that another version answered. */
  noteProblem: (problem: ApiProblem, response: Response | undefined) => void;
  /** Whether the call failed on a server of another version. An ended session (401) is not a version problem. */
  isOutOfDate: (error: unknown) => boolean;
  /** Asks the server for its version; `false`: it did not answer. No request in a local build or once a new version is known. */
  check: () => Promise<boolean>;
  /** Starts the checks (back to the tab, the interval); returns the stop function. */
  start: () => () => void;
}

/**
 * `buildVersion`: the version the frontend was built with (`import.meta.env.VITE_APP_VERSION`, set by the pipeline).
 * Without one (a local build) it never compares and never checks.
 */
export function createAppVersionWatch(
  buildVersion: string | undefined,
  { request, checkIntervalMinutes = 0 }: AppVersionWatchOptions = {},
): AppVersionWatch {
  const listeners = new Set<() => void>();
  const outOfDate = new WeakSet();
  let isNewVersionAvailable = false;
  const isOtherVersion = (response: Response) => {
    const version = response.headers.get(appVersionHeader);
    return Boolean(buildVersion && version && version !== buildVersion);
  };
  const observe = (response: Response) => {
    if (isNewVersionAvailable || !isOtherVersion(response)) {
      return;
    }
    isNewVersionAvailable = true;
    for (const listener of listeners) {
      listener();
    }
  };
  const check = async () => {
    if (!buildVersion || !request || isNewVersionAvailable) {
      return true;
    }
    try {
      observe(await request());
      return true;
    } catch {
      return false;
    }
  };
  return {
    observe,
    isNewVersionAvailable: () => isNewVersionAvailable,
    subscribe(listener) {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
    noteProblem(problem, response) {
      if (response && problem.kind !== 'unauthorized' && isOtherVersion(response)) {
        outOfDate.add(problem);
      }
    },
    isOutOfDate: (error) => typeof error === 'object' && error !== null && outOfDate.has(error),
    check,
    start() {
      const checkWhenVisible = () => {
        if (document.visibilityState === 'visible') {
          void check();
        }
      };
      document.addEventListener('visibilitychange', checkWhenVisible);
      const timer =
        checkIntervalMinutes > 0
          ? setInterval(checkWhenVisible, checkIntervalMinutes * 60_000)
          : undefined;
      return () => {
        document.removeEventListener('visibilitychange', checkWhenVisible);
        clearInterval(timer);
      };
    },
  };
}

const checkTimeoutMs = 10_000;

/** The version check's request: the API's liveness endpoint, without cookies, so it never keeps a session alive. */
export const fetchAppVersion = (apiBaseUrl: string): Promise<Response> =>
  fetch(`${apiBaseUrl.replace(/\/$/, '')}/health/live`, {
    credentials: 'omit',
    cache: 'no-store',
    signal: AbortSignal.timeout(checkTimeoutMs),
  });

/** Wraps the API client's fetch so every response passes the watch. */
export function withAppVersion(
  watch: AppVersionWatch,
  fetch: (request: Request) => Promise<Response>,
): (request: Request) => Promise<Response> {
  return async (request) => {
    const response = await fetch(request);
    watch.observe(response);
    return response;
  };
}

/** Reloads the page; an app with a service worker passes its own `refreshApp` to `startApp` (activate the waiting worker, then reload). */
export const reloadPage = (): void => {
  window.location.reload();
};
