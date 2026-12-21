import type { I18n } from '@moderato-dev/i18n';
import { I18nProvider } from '@moderato-dev/i18n';
import {
  UiProvider,
  type DeepPartial,
  type UiComponents,
  type UiMessages,
} from '@moderato-dev/ui-contracts';
import { QueryClientProvider, type QueryClient } from '@tanstack/react-query';
import { RouterProvider, type AnyRouter } from '@tanstack/react-router';
import {
  StrictMode,
  useCallback,
  useEffect,
  useMemo,
  useSyncExternalStore,
  type ReactNode,
} from 'react';
import { createRoot } from 'react-dom/client';
import { configureApi } from './api.js';
import { watchColorScheme } from './color-scheme.js';
import { AuthProvider } from './auth-react.js';
import { createBffAuth, type BffAuth } from './auth.js';
import { loadRuntimeConfig, type RuntimeConfig } from './config.js';
import { ShellContext, type ShellContextValue } from './context.js';
import { ErrorBoundary } from './errors.js';
import { defaultShellMessages, type ShellMessages } from './messages.js';
import { followDocumentLanguage, shellMessagesOf } from './shell-i18n.js';
import { createSessionWatch, type SessionWatch } from './session.js';
import { LayoutContext, type LayoutComponent } from './routing.js';
import { EnvironmentBanner } from './environment-banner.js';
import {
  createEnvironmentWatch,
  withEnvironment,
  type EnvironmentBannerOptions,
  type EnvironmentWatch,
} from './environment.js';
import { NewVersionBanner } from './version-banner.js';
import {
  createAppVersionWatch,
  reloadPage,
  withAppVersion,
  type AppVersionWatch,
} from './version.js';
import {
  createTelemetrySink,
  errorLogger,
  validationMismatchLogger,
  problemLogger,
  reportWebVitals,
  withTraceparent,
  type TelemetrySink,
} from './telemetry.js';

export interface ShellProviderProps {
  config: RuntimeConfig;
  /** The BFF client, or `false`: the app has no sign-in (ADR-0036 `none`): no `/bff` calls, no idle sign-out, no user. Required, so a forgotten client does not compile. */
  auth: BffAuth | false;
  queryClient: QueryClient;
  components: UiComponents;
  navigate: (to: string) => void;
  telemetry?: TelemetrySink;
  i18n?: I18n;
  /** Overrides; the shell texts come from its own i18n namespace `shell` (en, nl), else English. */
  messages?: { ui?: DeepPartial<UiMessages>; shell?: DeepPartial<ShellMessages> };
  layout?: LayoutComponent;
  /** Rendered while the user loads (and while redirecting to login). */
  loading?: ReactNode;
  /** Compares API response versions with the build's; on a mismatch the shell shows the new version banner (ADR-0046). */
  versionWatch?: AppVersionWatch;
  /** The banner's refresh action. Default: reload the page. A PWA activates its waiting service worker, then reloads. */
  refreshApp?: () => void;
  /** The environment: `startApp` passes the one its API client reports to; default: the one of `config.environment`. */
  environmentWatch?: EnvironmentWatch;
  /** The app's environment banner rule (hidden environments, labels, tones); `false` switches the banner off. Default: all but `Production`. */
  environmentBanner?: EnvironmentBannerOptions | false;
  /** Knows when the session is gone (shows the session-expired dialog). `startApp` passes the one its API client reports 401s to; default: one made here. */
  sessionWatch?: SessionWatch;
  children: ReactNode;
}

const mergeShell = (
  base: ShellMessages,
  overrides: DeepPartial<ShellMessages> | undefined,
): ShellMessages => ({
  ...base,
  ...overrides,
  error: { ...base.error, ...overrides?.error },
  unsavedChanges: { ...base.unsavedChanges, ...overrides?.unsavedChanges },
  pageNotFound: { ...base.pageNotFound, ...overrides?.pageNotFound },
  colorScheme: { ...base.colorScheme, ...overrides?.colorScheme },
  newVersion: { ...base.newVersion, ...overrides?.newVersion },
  environment: { ...base.environment, ...overrides?.environment },
  sessionExpired: { ...base.sessionExpired, ...overrides?.sessionExpired },
});

/** The app's current language; re-renders on `changeLanguage`. */
function useLanguage(i18n: I18n | undefined): string | undefined {
  const subscribe = useCallback(
    (onChange: () => void) => {
      i18n?.on('languageChanged', onChange);
      return () => {
        i18n?.off('languageChanged', onChange);
      };
    },
    [i18n],
  );
  return useSyncExternalStore(subscribe, () => i18n?.language);
}

/** Every provider in its order; `startApp` uses it, tests and Storybook can too. */
export function ShellProvider({
  config,
  auth,
  queryClient,
  components,
  navigate,
  telemetry = createTelemetrySink(undefined),
  i18n,
  messages,
  layout,
  loading = null,
  versionWatch,
  refreshApp = reloadPage,
  sessionWatch,
  environmentWatch,
  environmentBanner,
  children,
}: ShellProviderProps) {
  const environment = useMemo(
    () => environmentWatch ?? createEnvironmentWatch(config.environment),
    [environmentWatch, config.environment],
  );
  const session = useMemo(
    () => sessionWatch ?? createSessionWatch({ auth, bffBaseUrl: config.bffBaseUrl }),
    [sessionWatch, auth, config.bffBaseUrl],
  );
  const language = useLanguage(i18n);
  const shell = useMemo<ShellContextValue>(
    () => ({
      config,
      auth,
      telemetry,
      session,
      // The shell namespace in the current language (`language` re-runs this on a change), else English.
      messages: mergeShell(
        i18n && language ? shellMessagesOf(i18n) : defaultShellMessages,
        messages?.shell,
      ),
    }),
    [config, auth, telemetry, session, i18n, language, messages?.shell],
  );
  const onError = useMemo(() => errorLogger(telemetry), [telemetry]);
  // Every failed save (TanStack Query's mutation cache): a validation problem the form's schema let through is logged.
  useEffect(() => {
    const logMismatch = validationMismatchLogger(telemetry);
    return queryClient.getMutationCache().subscribe((event) => {
      if (event.type === 'updated' && event.action.type === 'error') {
        logMismatch(event.action.error);
      }
    });
  }, [queryClient, telemetry]);
  const framed = (
    <>
      <EnvironmentBanner watch={environment} options={environmentBanner} />
      {versionWatch && <NewVersionBanner watch={versionWatch} refreshApp={refreshApp} />}
      <LayoutContext value={layout ?? (({ children: c }) => c)}>{children}</LayoutContext>
    </>
  );
  const content = (
    <ShellContext value={shell}>
      <UiProvider
        components={components}
        navigate={navigate}
        {...(messages?.ui ? { messages: messages.ui } : {})}
      >
        <ErrorBoundary onError={onError}>
          <QueryClientProvider client={queryClient}>
            <components.ToastProvider>
              {auth ? <AuthProvider loading={loading}>{framed}</AuthProvider> : framed}
            </components.ToastProvider>
          </QueryClientProvider>
        </ErrorBoundary>
      </UiProvider>
    </ShellContext>
  );
  return i18n ? <I18nProvider i18n={i18n}>{content}</I18nProvider> : content;
}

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
