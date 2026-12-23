import type { QueryClient } from '@tanstack/react-query';
import { RouterProvider, type AnyRouter } from '@tanstack/react-router';
import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { configureApi } from './api.js';
import { watchColorScheme } from './color-scheme.js';
import { createBffAuth } from './auth.js';
import { loadRuntimeConfig } from './config.js';
import { followDocumentLanguage } from './shell-i18n.js';
import { createSessionWatch } from './session.js';
import { createEnvironmentWatch, withEnvironment } from './environment.js';
import { createAppVersionWatch, withAppVersion } from './version.js';
import {
  createTelemetrySink,
  problemLogger,
  reportWebVitals,
  withTraceparent,
} from './telemetry.js';
import { ShellProvider, type ShellProviderProps } from './shell-provider.js';

export interface StartAppOptions extends Pick<
  ShellProviderProps,
  'components' | 'i18n' | 'messages' | 'layout' | 'loading' | 'refreshApp' | 'environmentBanner'
> {
  /** The app's router (`createAppRouter(routeTree, queryClient)`), registered for type-safe links. */
  router: AnyRouter;
  queryClient: QueryClient;
  /** Element to render into; default `#root`. */
  container?: Element;
  configUrl?: string;
  /**
   * `false`: an app without user sign-in (`--auth none`, ADR-0036): no BFF client, no `/bff` calls, no idle sign-out,
   * a 401 is shown as a problem instead of sending to login. Default `true`. The template sets it, never a runtime probe.
   */
  signIn?: boolean;
  /**
   * The version this frontend was built with (`import.meta.env.VITE_APP_VERSION`, set by the pipeline from the git tag, ADR-0046).
   * When an API response carries another `Moderato-App-Version`, the shell shows the new version banner. Absent (a local build): no check.
   */
  appVersion?: string | undefined;
}

/**
 * Boots an app: applies and watches the remembered colour scheme, keeps `<html lang>` on the i18n language, loads `/config.json`, wires the API client (CSRF header, `traceparent`,
 * 401 → session-expired dialog, problem logging, app version check, environment header), shows the environment banner, reports Core Web Vitals and renders the providers and router. `signIn: false`: without the BFF.
 */
export async function startApp({
  router,
  queryClient,
  container,
  configUrl,
  signIn = true,
  appVersion,
  ...rest
}: StartAppOptions): Promise<void> {
  watchColorScheme();
  if (rest.i18n) {
    followDocumentLanguage(rest.i18n);
  }
  const config = await loadRuntimeConfig(configUrl);
  const telemetry = createTelemetrySink(config.telemetryEndpoint);
  const auth = signIn ? createBffAuth({ bffBaseUrl: config.bffBaseUrl }) : false;
  const logProblem = problemLogger(telemetry, { sessionEnds: Boolean(auth) });
  const versionWatch = createAppVersionWatch(appVersion);
  const sessionWatch = createSessionWatch({ auth, bffBaseUrl: config.bffBaseUrl });
  const environmentWatch = createEnvironmentWatch(config.environment);
  configureApi({
    baseUrl: config.apiBaseUrl,
    fetch: withEnvironment(
      environmentWatch,
      withAppVersion(
        versionWatch,
        withTraceparent((request) => fetch(request)),
      ),
    ),
    onProblem: (problem) => {
      logProblem(problem);
      if (problem.kind === 'unauthorized') {
        sessionWatch.expire();
      }
    },
  });
  reportWebVitals(telemetry);
  const root = container ?? document.getElementById('root');
  if (!root) {
    throw new Error('startApp needs a container element (default #root).');
  }
  createRoot(root).render(
    <StrictMode>
      <ShellProvider
        config={config}
        auth={auth}
        queryClient={queryClient}
        telemetry={telemetry}
        navigate={(to) => void router.navigate({ to })}
        versionWatch={versionWatch}
        sessionWatch={sessionWatch}
        environmentWatch={environmentWatch}
        {...rest}
      >
        <RouterProvider router={router} />
      </ShellProvider>
    </StrictMode>,
  );
}
