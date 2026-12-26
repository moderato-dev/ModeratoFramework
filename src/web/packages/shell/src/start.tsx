import { fetchWithProgress } from '@moderato-dev/api';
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
import { stepUpOf } from './step-up.js';
import { inTenant } from './tenant-path.js';
import { pageAddress } from './unit-path.js';
import { withUnitRename } from './unit-rename.js';
import { arriveInUnit } from './unit-switch.js';
import { createEnvironmentWatch, withEnvironment } from './environment.js';
import { createAppVersionWatch, fetchAppVersion, withAppVersion } from './version.js';
import {
  createTelemetrySink,
  problemLogger,
  reportWebVitals,
  withTraceparent,
} from './telemetry.js';
import { ShellProvider, type ShellProviderProps } from './shell-provider.js';

export interface StartAppOptions extends Pick<
  ShellProviderProps,
  'i18n' | 'messages' | 'layout' | 'noTenantPage' | 'loading' | 'refreshApp' | 'environmentBanner'
> {
  /** The app's router (`createAppRouter(routeTree, queryClient)`), registered for type-safe links. */
  router: AnyRouter;
  queryClient: QueryClient;
  /** Element to render into; default `#root`. */
  container?: Element;
  configUrl?: string;
  /**
   * `false`: an app without user sign-in (`--auth none`, ADR-0036): no BFF client, no `/bff` calls, no screen lock,
   * a 401 is shown as a problem instead of sending to login. Default `true`. The template sets it, never a runtime probe.
   */
  signIn?: boolean;
  /**
   * The version of this build (`VITE_APP_VERSION`, ADR-0046). An API response with another `Moderato-App-Version` shows
   * the new version banner; coming back to the tab checks with one small request. Absent (a local build): no check.
   */
  appVersion?: string | undefined;
  /** Also check the version every so many minutes while the tab is visible. Default: off. */
  versionCheckIntervalMinutes?: number;
}

/**
 * Boots an app: loads `/config.json`, wires the API client, colour scheme, language, telemetry and banners, and renders
 * the providers and router; at the path of a tenant or a unit (`tenantPath`, `unitPaths`) all of it works under that
 * path. `signIn: false`: without the BFF.
 */
export async function startApp({
  router,
  queryClient,
  container,
  configUrl,
  signIn = true,
  appVersion,
  versionCheckIntervalMinutes,
  ...rest
}: StartAppOptions): Promise<void> {
  watchColorScheme();
  if (rest.i18n) {
    followDocumentLanguage(rest.i18n);
  }
  const settings = await loadRuntimeConfig(configUrl);
  const { tenantBase, unitBase } = pageAddress(settings, window.location.pathname);
  const config = inTenant(settings, tenantBase, unitBase);
  const basepath = tenantBase + unitBase;
  if (basepath !== '') {
    router.update({ ...router.options, basepath });
  }
  arriveInUnit(router);
  const telemetry = createTelemetrySink(config.telemetryEndpoint);
  const auth = signIn
    ? createBffAuth({ bffBaseUrl: config.bffBaseUrl, homeUrl: `${tenantBase}/` })
    : false;
  const logProblem = problemLogger(telemetry, { sessionEnds: Boolean(auth) });
  const versionWatch = createAppVersionWatch(appVersion, {
    request: () => fetchAppVersion(config.apiBaseUrl),
    checkIntervalMinutes: versionCheckIntervalMinutes,
  });
  const sessionWatch = createSessionWatch({ auth, bffBaseUrl: config.bffBaseUrl, tenantBase });
  const environmentWatch = createEnvironmentWatch(config.environment);
  configureApi({
    baseUrl: config.apiBaseUrl,
    fetch: withEnvironment(
      environmentWatch,
      withAppVersion(
        versionWatch,
        withTraceparent(withUnitRename(basepath, unitBase !== '', fetchWithProgress)),
      ),
    ),
    onProblem: (problem) => {
      logProblem(problem);
      if (problem.kind === 'unauthorized') {
        const question = stepUpOf(problem);
        if (question) {
          sessionWatch.stepUp.ask(question);
        } else {
          sessionWatch.expire();
        }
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
        basePath={basepath}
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
