import type { Tone } from '../../base.js';

export interface ToastOptions {
  tone: Exclude<Tone, 'neutral'>;
  title: string;
  description?: string;
  /** Milliseconds; omit for the adapter default; `0` keeps it until dismissed. */
  timeout?: number;
}

export interface ToastApi {
  show: (toast: ToastOptions) => string;
  dismiss: (id: string) => void;
}
