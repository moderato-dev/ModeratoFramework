import { isApiProblem } from '@moderato-dev/api';
import { retryAfterSeconds, retryWait } from '@moderato-dev/i18n';
import type { DeepPartial } from '@moderato-dev/ui-contracts';
import { shellLocales, type ShellKey } from './locales/index.js';

/** Texts the shell renders itself: its i18n namespace `shell` (en, nl), else English; `messages.shell` overrides one. */
export interface ShellMessages {
  loading: string;
  error: {
    title: string;
    retry: string;
    /** Shown with the backend's trace id so support can find the server trace. */
    reference: (traceId: string) => string;
    network: string;
    server: string;
    forbidden: string;
    notFound: string;
    unexpected: string;
    /** A validation problem the form's schema did not catch (client and server disagree). */
    invalid: string;
    /** A concurrency conflict (`concurrency.*`): changed meanwhile, reload. */
    conflict: string;
    /** Over a rate limit (429); the seconds to wait when the server says so (`Retry-After`). */
    tooManyRequests: (retryAfterSeconds: number | undefined) => string;
  };
  /** Why a file of an upload field cannot be used. */
  file: {
    typeNotAllowed: string;
    tooLarge: string;
    empty: string;
    infected: string;
    scanFailed: string;
  };
  unsavedChanges: { title: string; body: string; stay: string; leave: string };
  pageNotFound: { title: string; body: string; home: string };
  colorScheme: { label: string; system: string; light: string; dark: string };
  /** The session-expired dialog: the page and its form stay (ADR-0047). */
  sessionExpired: { title: string; body: string; signIn: string };
  /** The lock screen: covers the page after the lock time (ADR-0047). */
  screenLock: { title: string; body: string; signIn: string; signOut: string };
  /** The page of a signed-in user without a tenant. */
  noTenant: { title: string; body: string; signOut: string };
  /** The breadcrumb of the units (`UnitBreadcrumb`). */
  units: { tenant: string; archived: string };
  /** The new version banner (ADR-0046). */
  newVersion: { title: string; body: string; missingPage: string; refresh: string };
  /** A call that failed on a server of another version (ADR-0046). */
  outOfDate: { title: string; body: string };
  /** The environment banner (ADR-0054). */
  environment: { body: (name: string) => string };
}

/** A shell text by key with its ICU values (`{traceId}`). */
export type ShellText = (key: ShellKey, values?: Record<string, string>) => string;

function tooManyRequests(text: ShellText, seconds: number | undefined): string {
  if (seconds === undefined) {
    return text('error.tooManyRequests');
  }

  const { unit, count } = retryWait(seconds);
  return text(
    unit === 'minutes' ? 'error.tooManyRequestsMinutes' : 'error.tooManyRequestsSeconds',
    { count: String(count) },
  );
}

/** The shell's texts from one source of them (the English defaults, or the app's i18n `shell` namespace). */
export function toShellMessages(text: ShellText): ShellMessages {
  const group = <K extends string>(prefix: string, keys: readonly K[]) =>
    Object.fromEntries(keys.map((k) => [k, text(`${prefix}.${k}` as ShellKey)])) as Record<
      K,
      string
    >;
  return {
    loading: text('loading'),
    error: {
      ...group('error', [
        'title',
        'retry',
        'network',
        'server',
        'forbidden',
        'notFound',
        'unexpected',
        'invalid',
        'conflict',
      ]),
      reference: (traceId) => text('error.reference', { traceId }),
      tooManyRequests: (seconds) => tooManyRequests(text, seconds),
    },
    file: group('file', ['typeNotAllowed', 'tooLarge', 'empty', 'infected', 'scanFailed']),
    unsavedChanges: group('unsavedChanges', ['title', 'body', 'stay', 'leave']),
    pageNotFound: group('pageNotFound', ['title', 'body', 'home']),
    colorScheme: group('colorScheme', ['label', 'system', 'light', 'dark']),
    sessionExpired: group('sessionExpired', ['title', 'body', 'signIn']),
    screenLock: group('screenLock', ['title', 'body', 'signIn', 'signOut']),
    noTenant: group('noTenant', ['title', 'body', 'signOut']),
    units: group('units', ['tenant', 'archived']),
    newVersion: group('newVersion', ['title', 'body', 'missingPage', 'refresh']),
    outOfDate: group('outOfDate', ['title', 'body']),
    environment: { body: (name) => text('environment.body', { name }) },
  };
}

/** `{name}` → its value; the English defaults have no other ICU syntax. */
export const englishText: ShellText = (key, values = {}) =>
  shellLocales.en[key].replace(/\{(\w+)\}/g, (_, name: string) => values[name] ?? '');

/** The English texts: the shell without i18n. */
export const defaultShellMessages: ShellMessages = toShellMessages(englishText);

/** Formats a `messageKey` + `parameters` from the app's catalogue; `undefined` when the key is unknown. */
export type FormatMessageKey = (
  key: string,
  parameters?: Record<string, unknown>,
) => string | undefined;

/** The user-facing text of an error. Validation: its `messageKey` text, else the generic `invalid` (field messages come from the form's schema). Concurrency: `conflict`. A rate limit: its `messageKey` text, else when to try again. Business problems: the catalogue's text for `messageKey` + `parameters` (ADR-0045), else the backend's `detail`, else `title`. */
export function describeError(
  error: unknown,
  messages: ShellMessages,
  formatKey?: FormatMessageKey,
): string {
  if (!isApiProblem(error)) {
    return messages.error.unexpected;
  }
  const ofKey = error.messageKey
    ? formatKey?.(error.messageKey, { ...error.parameters })
    : undefined;
  if (error.isRateLimited) {
    return ofKey ?? messages.error.tooManyRequests(retryAfterSeconds(error.response));
  }
  switch (error.kind) {
    case 'network':
      return messages.error.network;
    case 'server':
      return messages.error.server;
    case 'forbidden':
      return messages.error.forbidden;
    case 'validation':
      return ofKey ?? messages.error.invalid;
    case 'business':
      if (error.isConcurrencyConflict) {
        return messages.error.conflict;
      }
      if (error.isNotFound) {
        return messages.error.notFound;
      }
      return ofKey ?? error.detail ?? error.title ?? messages.error.unexpected;
    case 'unauthorized':
      return messages.error.unexpected;
  }
}

export const mergeShellMessages = (
  base: ShellMessages,
  overrides: DeepPartial<ShellMessages> | undefined,
): ShellMessages => ({
  ...base,
  ...overrides,
  error: { ...base.error, ...overrides?.error },
  file: { ...base.file, ...overrides?.file },
  unsavedChanges: { ...base.unsavedChanges, ...overrides?.unsavedChanges },
  pageNotFound: { ...base.pageNotFound, ...overrides?.pageNotFound },
  colorScheme: { ...base.colorScheme, ...overrides?.colorScheme },
  noTenant: { ...base.noTenant, ...overrides?.noTenant },
  units: { ...base.units, ...overrides?.units },
  newVersion: { ...base.newVersion, ...overrides?.newVersion },
  outOfDate: { ...base.outOfDate, ...overrides?.outOfDate },
  environment: { ...base.environment, ...overrides?.environment },
  sessionExpired: { ...base.sessionExpired, ...overrides?.sessionExpired },
  screenLock: { ...base.screenLock, ...overrides?.screenLock },
});
