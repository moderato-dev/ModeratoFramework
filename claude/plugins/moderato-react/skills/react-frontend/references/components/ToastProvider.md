# ToastProvider

<!-- Generated from src/web/packages/ui-contracts/src/feedback/ToastProvider/ToastProvider.contract.ts: node scripts/component-docs.mjs -->

The place where toasts appear, once around the app (the shell renders it). Show one: `useToast().show(…)` from `@moderato-dev/ui-contracts`.

```tsx
import { ToastProvider } from '@moderato-dev/ui-contracts/components';

<ToastProvider>
  <ToastDemo />
</ToastProvider>
```

## Behaviour

- Keyboard: F6 moves the focus to the toasts; Tab reaches the dismiss button.
- Accessibility: A named region; a new toast is announced without taking the focus.
- A toast goes away after its `timeout`; the time stops while the pointer or the focus is on it.
- For a confirmation, never for something the user must act on: that is an `Alert`.

## Props

|Name|Type|Default|What|
|-|-|-|-|
|`children` (required)|`ReactNode`||The app.|

## Types

```ts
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

/** Meaning of a message or status; the adapter gives it a colour. */
export type Tone = 'neutral' | 'info' | 'success' | 'warning' | 'danger';
```
