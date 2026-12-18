import { isApiProblem } from '@moderato-dev/api';

/** Texts the shell renders itself; apps pass translations (e.g. from their i18n namespace). */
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
  };
  unsavedChanges: { title: string; body: string; stay: string; leave: string };
  pageNotFound: { title: string; body: string; home: string };
  colorScheme: { label: string; system: string; light: string; dark: string };
  /** The session-expired dialog: the page and its form stay (ADR-0047). */
  sessionExpired: { title: string; body: string; signIn: string };
  /** The new version banner (ADR-0046). */
  newVersion: { title: string; body: string; refresh: string };
}

export const defaultShellMessages: ShellMessages = {
  loading: 'Loading…',
  error: {
    title: 'Something went wrong',
    retry: 'Try again',
    reference: (traceId) => `Reference: ${traceId}`,
    network: 'The server cannot be reached. Check your connection.',
    server: 'The server could not handle the request. Try again later.',
    forbidden: 'You do not have access to this.',
    notFound: 'This item does not exist (anymore).',
    unexpected: 'An unexpected error occurred.',
  },
  unsavedChanges: { title: 'Leave without saving?', body: 'Your changes will be lost.', stay: 'Stay', leave: 'Leave' },
  pageNotFound: { title: 'Page not found', body: 'The address does not exist.', home: 'Go to the start page' },
  colorScheme: { label: 'Colour scheme', system: 'System', light: 'Light', dark: 'Dark' },
  sessionExpired: {
    title: 'You have been signed out',
    body: 'Sign in again to continue. Your page stays open, so you can save your changes afterwards.',
    signIn: 'Sign in',
  },
  newVersion: {
    title: 'A new version is available',
    body: 'Save your work, then refresh to use it.',
    refresh: 'Refresh',
  },
};

/** Formats a `messageKey` + `parameters` from the app's catalogue; `undefined` when the key is unknown. */
export type FormatMessageKey = (key: string, parameters?: Record<string, unknown>) => string | undefined;

/** The user-facing text of an error. Business problems: the catalogue's text for `messageKey` + `parameters` (ADR-0045), else the backend's `detail`, else `title`. */
export function describeError(error: unknown, messages: ShellMessages, formatKey?: FormatMessageKey): string {
  if (!isApiProblem(error)) return messages.error.unexpected;
  switch (error.kind) {
    case 'network':
      return messages.error.network;
    case 'server':
      return messages.error.server;
    case 'forbidden':
      return messages.error.forbidden;
    case 'business':
    case 'validation':
      if (error.isNotFound) return messages.error.notFound;
      return (
        (error.messageKey ? formatKey?.(error.messageKey, { ...error.parameters }) : undefined) ??
        error.detail ??
        error.title ??
        messages.error.unexpected
      );
    case 'unauthorized':
      return messages.error.unexpected;
  }
}
