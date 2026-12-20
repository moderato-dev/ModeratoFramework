import type { I18n } from '@moderato-dev/i18n';
import { I18nProvider } from '@moderato-dev/i18n';
import { UiProvider, type DeepPartial, type UiComponents, type UiMessages } from '@moderato-dev/ui-contracts';
import { QueryClientProvider, type QueryClient } from '@tanstack/react-query';
import { RouterProvider, type AnyRouter } from '@tanstack/react-router';
import { StrictMode, useMemo, type ReactNode } from 'react';
import { createRoot } from 'react-dom/client';
import { configureApi } from './api.js';
import { watchColorScheme } from './color-scheme.js';
import { AuthProvider } from './auth-react.js';
import { createBffAuth, type BffAuth } from './auth.js';
import { loadRuntimeConfig, type RuntimeConfig } from './config.js';
import { ShellContext, type ShellContextValue } from './context.js';
import { ErrorBoundary } from './errors.js';
import { defaultShellMessages, type ShellMessages } from './messages.js';
import { createSessionWatch, type SessionWatch } from './session.js';
import { LayoutContext, type LayoutComponent } from './routing.js';
import { NewVersionBanner } from './version-banner.js';
import { createAppVersionWatch, reloadPage, withAppVersion, type AppVersionWatch } from './version.js';
import {
  createTelemetrySink,
  errorLogger,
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
  messages?: { ui?: DeepPartial<UiMessages>; shell?: DeepPartial<ShellMessages> };
  layout?: LayoutComponent;
  /** Rendered while the user loads (and while redirecting to login). */
  loading?: ReactNode;
  /** Compares API response versions with the build's; on a mismatch the shell shows the new version banner (ADR-0046). */
  versionWatch?: AppVersionWatch;
  /** The banner's refresh action. Default: reload the page. A PWA activates its waiting service worker, then reloads. */
  refreshApp?: () => void;
  /** Knows when the session is gone (shows the session-expired dialog). `startApp` passes the one its API client reports 401s to; default: one made here. */
  sessionWatch?: SessionWatch;
  children: ReactNode;
}

const mergeShell = (overrides: DeepPartial<ShellMessages> | undefined): ShellMessages => ({
  ...defaultShellMessages,
  ...overrides,
  error: { ...defaultShellMessages.error, ...overrides?.error },
  unsavedChanges: { ...defaultShellMessages.unsavedChanges, ...overrides?.unsavedChanges },
  pageNotFound: { ...defaultShellMessages.pageNotFound, ...overrides?.pageNotFound },
  colorScheme: { ...defaultShellMessages.colorScheme, ...overrides?.colorScheme },
  newVersion: { ...defaultShellMessages.newVersion, ...overrides?.newVersion },
  sessionExpired: { ...defaultShellMessages.sessionExpired, ...overrides?.sessionExpired },
});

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
  children,
}: ShellProviderProps) {
  const session = useMemo(
    () => sessionWatch ?? createSessionWatch({ auth, bffBaseUrl: config.bffBaseUrl }),
    [sessionWatch, auth, config.bffBaseUrl],
  );
  const shell = useMemo<ShellContextValue>(
    () => ({ config, auth, telemetry, session, messages: mergeShell(messages?.shell) }),
    [config, auth, telemetry, session, messages?.shell],
  );
  const onError = useMemo(() => errorLogger(telemetry), [telemetry]);
  const framed = (
    <>
      {versionWatch && <NewVersionBanner watch={versionWatch} refreshApp={refreshApp} />}
      <LayoutContext value={layout ?? (({ children: c }) => c)}>{children}</LayoutContext>
    </>
  );
  const content = (
    <ShellContext value={shell}>
      <UiProvider components={components} navigate={navigate} {...(messages?.ui ? { messages: messages.ui } : {})}>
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
  'components' | 'i18n' | 'messages' | 'layout' | 'loading' | 'refreshApp'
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
 * Boots an app: applies and watches the remembered colour scheme, loads `/config.json`, wires the API client (CSRF header, `traceparent`,
 * 401 → session-expired dialog, problem logging, app version check), reports Core Web Vitals and renders the providers and router. `signIn: false`: without the BFF.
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
  const config = await loadRuntimeConfig(configUrl);
  const telemetry = createTelemetrySink(config.telemetryEndpoint);
  const auth = signIn ? createBffAuth({ bffBaseUrl: config.bffBaseUrl }) : false;
  const logProblem = problemLogger(telemetry, { sessionEnds: Boolean(auth) });
  const versionWatch = createAppVersionWatch(appVersion);
  const sessionWatch = createSessionWatch({ auth, bffBaseUrl: config.bffBaseUrl });
  configureApi({
    baseUrl: config.apiBaseUrl,
    fetch: withAppVersion(
      versionWatch,
      withTraceparent((request) => fetch(request)),
    ),
    onProblem: (problem) => {
      logProblem(problem);
      if (problem.kind === 'unauthorized') sessionWatch.expire();
    },
  });
  reportWebVitals(telemetry);
  const root = container ?? document.getElementById('root');
  if (!root) throw new Error('startApp needs a container element (default #root).');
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
        {...rest}
      >
        <RouterProvider router={router} />
      </ShellProvider>
    </StrictMode>,
  );
}
