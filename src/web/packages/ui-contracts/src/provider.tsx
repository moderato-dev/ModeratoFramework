import { createContext, use, useMemo, type ReactNode } from 'react';
import type { ToastApi } from './feedback/ToastProvider/ToastProvider.contract.js';
import { mergeMessages, type DeepPartial, type UiMessages } from './messages.js';

export interface UiEnvironment {
  /** Client-side navigation (the shell passes the router's). */
  navigate: (to: string) => void;
  /** The `href` of a link to a page of the app: with the base path, so a new tab opens the same page. */
  hrefOf: (to: string) => string;
  messages: UiMessages;
}

const UiContext = createContext<UiEnvironment | null>(null);

export interface UiProviderProps {
  navigate: (to: string) => void;
  /** The path the app runs under, e.g. `/t/acme`; default: the root. */
  basePath?: string;
  /** Translated texts rendered by the components themselves; missing ones fall back to English. */
  messages?: DeepPartial<UiMessages>;
  children: ReactNode;
}

export function UiProvider({ navigate, basePath = '', messages, children }: UiProviderProps) {
  const value = useMemo(
    () => ({
      navigate,
      hrefOf: (to: string) => (/^\/(?!\/)/.test(to) ? basePath + to : to),
      messages: mergeMessages(messages),
    }),
    [navigate, basePath, messages],
  );
  return <UiContext value={value}>{children}</UiContext>;
}

/** For adapters: navigation and the component texts. */
export function useUiEnvironment(): UiEnvironment {
  const env = use(UiContext);
  if (!env) {
    throw new Error('No UI environment: wrap the app in <UiProvider> (the shell does this).');
  }
  return env;
}

/** Provided by the adapter's `ToastProvider`. */
export const ToastContext = createContext<ToastApi | null>(null);

export function useToast(): ToastApi {
  const api = use(ToastContext);
  if (!api) {
    throw new Error("useToast needs the adapter's ToastProvider (the shell renders it).");
  }
  return api;
}
