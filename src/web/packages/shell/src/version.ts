/** The header with the app version on every API response (ADR-0046, `Moderato.ServiceDefaults`). */
export const appVersionHeader = 'Moderato-App-Version';

/** Compares the version of each API response with the version this frontend was built with. */
export interface AppVersionWatch {
  /** Reads the version header of a response. */
  observe: (response: Response) => void;
  /** `true` once the API answered with another version than the build's. */
  isNewVersionAvailable: () => boolean;
  /** Called once, on the first mismatch; returns the unsubscribe. */
  subscribe: (listener: () => void) => () => void;
}

/**
 * `buildVersion`: the version the frontend was built with (`import.meta.env.VITE_APP_VERSION`, set by the pipeline).
 * Without one (a local build) it never reports a new version.
 */
export function createAppVersionWatch(buildVersion: string | undefined): AppVersionWatch {
  const listeners = new Set<() => void>();
  let isNewVersionAvailable = false;
  return {
    observe(response) {
      if (isNewVersionAvailable || !buildVersion) {
        return;
      }
      const version = response.headers.get(appVersionHeader);
      if (!version || version === buildVersion) {
        return;
      }
      isNewVersionAvailable = true;
      for (const listener of listeners) {
        listener();
      }
    },
    isNewVersionAvailable: () => isNewVersionAvailable,
    subscribe(listener) {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
  };
}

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
