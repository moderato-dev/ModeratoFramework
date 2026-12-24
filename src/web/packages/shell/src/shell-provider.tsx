import type { I18n } from '@moderato-dev/i18n';
import { I18nProvider } from '@moderato-dev/i18n';
import {
  UiProvider,
  type DeepPartial,
  type UiComponents,
  type UiMessages,
} from '@moderato-dev/ui-contracts';
import { QueryClientProvider, type QueryClient } from '@tanstack/react-query';
import { useEffect, useMemo, type ReactNode } from 'react';
import { AuthProvider } from './auth-provider.js';
import type { BffAuth } from './auth.js';
import type { RuntimeConfig } from './config.js';
import { ShellContext, type ShellContextValue } from './context.js';
import { ErrorBoundary } from './error-boundary.js';
import { defaultShellMessages, mergeShellMessages, type ShellMessages } from './messages.js';
import { shellMessagesOf } from './shell-i18n.js';
import { createSessionWatch, type SessionWatch } from './session.js';
import { LayoutContext, type LayoutComponent } from './routing.js';
import { NoTenantBanner } from './no-tenant-banner.js';
import { EnvironmentBanner } from './environment-banner.js';
import {
  createEnvironmentWatch,
  type EnvironmentBannerOptions,
  type EnvironmentWatch,
} from './environment.js';
import { NewVersionBanner } from './version-banner.js';
import { reloadPage, type AppVersionWatch } from './version.js';
import {
  createTelemetrySink,
  errorLogger,
  validationMismatchLogger,
  type TelemetrySink,
} from './telemetry.js';
import { useLanguage } from './use-language.js';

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
      messages: mergeShellMessages(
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
      {auth && <NoTenantBanner />}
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
