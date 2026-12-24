import { createContext, use, useMemo, type ReactNode } from 'react';
import type { ToastApi } from './feedback/ToastProvider/ToastProvider.contract.js';
import { mergeMessages, type DeepPartial, type UiMessages } from './messages.js';

export interface UiEnvironment {
  /** Client-side navigation (the shell passes the router's). */
  navigate: (to: string) => void;
  messages: UiMessages;
}

const UiContext = createContext<UiEnvironment | null>(null);

export interface UiProviderProps {
  navigate: (to: string) => void;
  /** Translated texts rendered by the components themselves; missing ones fall back to English. */
  messages?: DeepPartial<UiMessages>;
  children: ReactNode;
}

export function UiProvider({ navigate, messages, children }: UiProviderProps) {
  const value = useMemo(
    () => ({ navigate, messages: mergeMessages(messages) }),
    [navigate, messages],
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
