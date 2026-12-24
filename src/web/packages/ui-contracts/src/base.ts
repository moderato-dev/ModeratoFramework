/**
 * Component contracts. Every text is already translated by the caller; every component forwards
 * `testId` to `data-testid` on its main element. No styling props: the adapter decides how it looks.
 */
export interface BaseProps {
  /** Forwarded to `data-testid` for Playwright (`getByTestId`). */
  testId?: string;
}

/** Meaning of a message or status; the adapter gives it a colour. */
export type Tone = 'neutral' | 'info' | 'success' | 'warning' | 'danger';
/** Space between things, from none to extra large. */
export type Space = 'none' | 'xs' | 'sm' | 'md' | 'lg' | 'xl';
