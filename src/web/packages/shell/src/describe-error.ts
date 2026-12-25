import { isApiProblem } from '@moderato-dev/api';
import { retryAfterSeconds } from '@moderato-dev/i18n';
import type { ShellMessages } from './messages.js';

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
