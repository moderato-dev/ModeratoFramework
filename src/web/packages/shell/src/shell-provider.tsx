import type { I18n } from '@moderato-dev/i18n';
import { I18nProvider } from '@moderato-dev/i18n';
import { UiProvider, type DeepPartial, type UiMessages } from '@moderato-dev/ui-contracts';
import { ToastProvider } from '@moderato-dev/ui-contracts/components';
import { QueryClientProvider, type QueryClient } from '@tanstack/react-query';
import { useEffect, useMemo, type ReactNode } from 'react';
import { AuthProvider } from './auth-provider.js';
import type { BffAuth } from './auth.js';
import type { RuntimeConfig } from './config.js';
import { ShellContext, type ShellContextValue } from './context.js';
import { ErrorBoundary } from './error-boundary.js';
import { defaultShellMessages, mergeShellMessages, type ShellMessages } from './messages.js';
import { shellMessagesOf, shellNamespace } from './shell-i18n.js';
import { createSessionWatch, type SessionWatch } from './session.js';
import { LayoutContext, type LayoutComponent } from './routing.js';
import { TenantGate } from './tenant-gate.js';
import { EnvironmentBanner } from './environment-banner.js';
import {
  createEnvironmentWatch,
  type EnvironmentBannerOptions,
  type EnvironmentWatch,
} from './environment.js';
import { NewVersionBanner } from './version-banner.js';
import { createAppVersionWatch, reloadPage, type AppVersionWatch } from './version.js';
import {
  createTelemetrySink,
  errorLogger,
  validationMismatchLogger,
  type TelemetrySink,
} from './telemetry.js';
import { UserLanguage } from './user-language.js';
import { useLanguage } from './use-language.js';

export interface ShellProviderProps {
  config: RuntimeConfig;
  /** The BFF client, or `false`: the app has no sign-in (ADR-0036 `none`): no `/bff` calls, no screen lock, no user. Required, so a forgotten client does not compile. */
  auth: BffAuth | false;
  queryClient: QueryClient;
  navigate: (to: string) => void;
  /** The path the app runs under, for the address of a link, e.g. `/t/acme`. `startApp` passes the tenant's and the unit's; default: the root. */
  basePath?: string;
  telemetry?: TelemetrySink;
  i18n?: I18n;
  /** Overrides; the shell texts come from its own i18n namespace `shell` (en, nl), else English. */
  messages?: { ui?: DeepPartial<UiMessages>; shell?: DeepPartial<ShellMessages> };
  layout?: LayoutComponent;
  /**
   * Shown instead of the app to a signed-in user who belongs to no organisation, e.g. the app's own page to create one.
   * `false`: the app's routes handle it. Default: a page that says so, with a sign-out button.
   */
  noTenantPage?: ReactNode;
  /** Rendered while the user loads (and while redirecting to login). */
  loading?: ReactNode;
  /** Compares the server's version with the build's (ADR-0046): the new version banner, failed calls, the check. Default: never compares. */
  versionWatch?: AppVersionWatch;
  /** The refresh action of the banner and of an out-of-date page. Default: reload the page. A PWA activates its waiting service worker, then reloads. */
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
  navigate,
  basePath = '',
  telemetry = createTelemetrySink(undefined),
  i18n,
  messages,
  layout,
  noTenantPage,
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
  const version = useMemo(() => versionWatch ?? createAppVersionWatch(undefined), [versionWatch]);
  useEffect(() => version.start(), [version]);
  const language = useLanguage(i18n);
  const shell = useMemo<ShellContextValue>(
    () => ({
      config,
      auth,
      telemetry,
      session,
      version,
      refreshApp,
      // The shell namespace in the current language (`language` re-runs this on a change), else English.
      messages: mergeShellMessages(
        i18n && language ? shellMessagesOf(i18n) : defaultShellMessages,
        messages?.shell,
      ),
      labelOf: ({ label, labelKey, namespace }) =>
        i18n && labelKey
          ? i18n.t(labelKey, { ns: namespace ?? shellNamespace, defaultValue: label })
          : label,
    }),
    [config, auth, telemetry, session, version, refreshApp, i18n, language, messages?.shell],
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
  const page = <LayoutContext value={layout ?? (({ children: c }) => c)}>{children}</LayoutContext>;
  const framed = (
    <>
      <EnvironmentBanner watch={environment} options={environmentBanner} />
      <NewVersionBanner />
      {auth && i18n ? <UserLanguage i18n={i18n} /> : null}
      {auth ? <TenantGate noTenantPage={noTenantPage}>{page}</TenantGate> : page}
    </>
  );
  const content = (
    <ShellContext value={shell}>
      <UiProvider
        navigate={navigate}
        basePath={basePath}
        {...(messages?.ui ? { messages: messages.ui } : {})}
      >
        <ErrorBoundary onError={onError}>
          <QueryClientProvider client={queryClient}>
            <ToastProvider>
              {auth ? <AuthProvider loading={loading}>{framed}</AuthProvider> : framed}
            </ToastProvider>
          </QueryClientProvider>
        </ErrorBoundary>
      </UiProvider>
    </ShellContext>
  );
  return i18n ? <I18nProvider i18n={i18n}>{content}</I18nProvider> : content;
}
