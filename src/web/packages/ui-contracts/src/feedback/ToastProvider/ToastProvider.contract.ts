import type { ReactNode } from 'react';
import type { Tone } from '../../base.js';

/** One toast: a short message that goes away by itself. */
export interface ToastOptions {
  /** Meaning and colour. */
  tone: Exclude<Tone, 'neutral'>;
  /** What happened, in a few words. */
  title: string;
  /** One more sentence. */
  description?: string;
  /** Milliseconds; leave out for the default of the adapter; `0` keeps it until dismissed. */
  timeout?: number;
}

/** What `useToast()` returns. */
export interface ToastApi {
  /** Shows a toast and returns its id. */
  show: (toast: ToastOptions) => string;
  /** Removes a toast before its time. */
  dismiss: (id: string) => void;
}

/**
 * The place where toasts appear, once around the app (the shell renders it). Show one: `useToast().show(…)` from `@moderato-dev/ui-contracts`.
 * @keyboard F6 moves the focus to the toasts; Tab reaches the dismiss button.
 * @a11y A named region; a new toast is announced without taking the focus.
 * @behaviour A toast goes away after its `timeout`; the time stops while the pointer or the focus is on it.
 * @behaviour For a confirmation, never for something the user must act on: that is an `Alert`.
 */
export interface ToastProviderProps {
  /** The app. */
  children: ReactNode;
}
