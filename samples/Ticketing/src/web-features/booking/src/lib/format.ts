import { isApiProblem } from '@moderato-dev/api';

/** Money for display; amounts travel as cents. */
export const formatMoney = (language: string, cents: number, currency = 'EUR') =>
  new Intl.NumberFormat(language, { style: 'currency', currency }).format(cents / 100);

/** The backend's (translated) problem text, or the fallback for anything else. */
export const problemText = (error: unknown, fallback: string) => (isApiProblem(error) && error.detail ? error.detail : fallback);
