const msPerSecond = 1000;
const secondsPerMinute = 60;
const maxSecondsShown = 90;

/** The texts for a call over a rate limit (429), for the shell and the sign-in pages (ADR-0069: those have no shell). */
export const tooManyRequestsTexts = {
  en: {
    unknown: 'Too many requests. Wait a moment and try again.',
    seconds: 'Too many requests. Wait {count} seconds and try again.',
    minutes: 'Too many requests. Wait {count} minutes and try again.',
  },
  nl: {
    unknown: 'Te veel aanvragen. Wacht even en probeer het opnieuw.',
    seconds: 'Te veel aanvragen. Wacht {count} seconden en probeer het opnieuw.',
    minutes: 'Te veel aanvragen. Wacht {count} minuten en probeer het opnieuw.',
  },
} as const;

/** How long to wait, for a text. */
export interface RetryWait {
  unit: 'seconds' | 'minutes';
  count: number;
}

/** Seconds until a retry can work, from `Retry-After` (seconds or a date); none without that header. */
export function retryAfterSeconds(response: Response | undefined): number | undefined {
  const header = response?.headers.get('Retry-After');
  if (!header) {
    return undefined;
  }

  const seconds = /^\d+$/.test(header)
    ? Number(header)
    : Math.ceil((Date.parse(header) - Date.now()) / msPerSecond);
  return Number.isNaN(seconds) ? undefined : Math.max(1, seconds);
}

/** Minutes when seconds are hard to picture; at least 2, so no language needs a singular. */
export const retryWait = (seconds: number): RetryWait =>
  seconds > maxSecondsShown
    ? { unit: 'minutes', count: Math.ceil(seconds / secondsPerMinute) }
    : { unit: 'seconds', count: Math.max(2, seconds) };

/** "Too many requests. Wait 42 seconds and try again." in the language, else in English. */
export function tooManyRequestsText(language: string, seconds: number | undefined): string {
  const isDutch = language.split('-')[0] === 'nl';
  const texts = tooManyRequestsTexts[isDutch ? 'nl' : 'en'];
  if (seconds === undefined) {
    return texts.unknown;
  }

  const { unit, count } = retryWait(seconds);
  return texts[unit].replace('{count}', String(count));
}
