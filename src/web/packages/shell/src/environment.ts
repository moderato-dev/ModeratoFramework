import type { ApiTransport } from '@moderato-dev/api';

/** The header with the host's environment on every response (`Moderato.Hosting` `AddModeratoFrontend`, ADR-0054). */
export const appEnvironmentHeader = 'Moderato-Environment';

/** The tones of the contract's `Alert`. */
export type EnvironmentTone = 'info' | 'success' | 'warning' | 'danger';

export const environmentTones: readonly EnvironmentTone[] = [
  'info',
  'success',
  'warning',
  'danger',
];

/** `config.json` `environment`: the host serves it from configuration (`Moderato:Frontend`); a static file may set it too. */
export interface AppEnvironment {
  /** `Development`, `Test`, `Acceptance`, `Production`, …: the host's environment name. */
  name: string;
  /** Short label for the banner and the document title prefix (`ACC`). Default: the app's label, else a known abbreviation, else the name. */
  label?: string;
  /** Default: the app's tone, else `info` for `Development`, `warning` otherwise. */
  tone?: EnvironmentTone;
  /** Shows or hides the banner, over the app's rule. */
  isBannerShown?: boolean;
}

/** The app's rule (`startApp({ environmentBanner })`); `false` switches the banner off. */
export interface EnvironmentBannerOptions {
  /** Environments without a banner. Default: `['Production']`. */
  hiddenIn?: readonly string[];
  /** Label per environment name, over the defaults (`Development` → `DEV`, `Acceptance` → `ACC`, …). */
  labels?: Readonly<Record<string, string>>;
  /** Tone per environment name. */
  tones?: Readonly<Record<string, EnvironmentTone>>;
}

/** What the banner shows. */
export interface EnvironmentBanner {
  name: string;
  label: string;
  tone: EnvironmentTone;
}

const defaultLabels: Readonly<Record<string, string>> = {
  Development: 'DEV',
  Testing: 'TEST',
  Test: 'TEST',
  Acceptance: 'ACC',
  Staging: 'STG',
  Production: 'PRD',
};

/** The banner for an environment, or `null`: no environment known, hidden by the host, the app or the rule. */
export function environmentBannerOf(
  environment: AppEnvironment | undefined,
  options: EnvironmentBannerOptions | false = {},
): EnvironmentBanner | null {
  if (!environment || options === false) {
    return null;
  }
  const { name } = environment;
  const isShown = environment.isBannerShown ?? !(options.hiddenIn ?? ['Production']).includes(name);
  if (!isShown) {
    return null;
  }
  return {
    name,
    label: environment.label ?? options.labels?.[name] ?? defaultLabels[name] ?? name,
    tone:
      environment.tone ?? options.tones?.[name] ?? (name === 'Development' ? 'info' : 'warning'),
  };
}

/** The environment: from `config.json`, else from the first API response with the header. */
export interface EnvironmentWatch {
  observe: (response: Response) => void;
  current: () => AppEnvironment | undefined;
  subscribe: (listener: () => void) => () => void;
}

export function createEnvironmentWatch(fromConfig: AppEnvironment | undefined): EnvironmentWatch {
  const listeners = new Set<() => void>();
  let environment = fromConfig;
  return {
    observe(response) {
      if (environment) {
        return;
      }
      const name = response.headers.get(appEnvironmentHeader);
      if (!name) {
        return;
      }
      environment = { name };
      for (const listener of listeners) {
        listener();
      }
    },
    current: () => environment,
    subscribe(listener) {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
  };
}

/** Wraps the API client's fetch so every response passes the watch. */
export function withEnvironment(watch: EnvironmentWatch, fetch: ApiTransport): ApiTransport {
  return async (request, upload) => {
    const response = await fetch(request, upload);
    watch.observe(response);
    return response;
  };
}
