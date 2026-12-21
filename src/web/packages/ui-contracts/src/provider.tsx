import { createContext, use, useMemo, type ComponentType, type ReactNode } from 'react';
import type { ToastApi } from './feedback/ToastProvider/ToastProvider.contract.js';
import type { ContractName, UiComponents } from './names.js';
import { mergeMessages, type DeepPartial, type UiMessages } from './messages.js';

export interface UiEnvironment {
  components: UiComponents;
  /** Client-side navigation (the shell passes the router's). */
  navigate: (to: string) => void;
  messages: UiMessages;
}

const UiContext = createContext<UiEnvironment | null>(null);

export interface UiProviderProps {
  /** The adapter's implementations, e.g. `tailwindComponents` from `@moderato-dev/ui-tailwind`. */
  components: UiComponents;
  navigate: (to: string) => void;
  /** Translated texts rendered by the components themselves; missing ones fall back to English. */
  messages?: DeepPartial<UiMessages>;
  children: ReactNode;
}

export function UiProvider({ components, navigate, messages, children }: UiProviderProps) {
  const value = useMemo(
    () => ({ components, navigate, messages: mergeMessages(messages) }),
    [components, navigate, messages],
  );
  return <UiContext value={value}>{children}</UiContext>;
}

/** For adapters: navigation and the component texts. */
export function useUiEnvironment(): UiEnvironment {
  const env = use(UiContext);
  if (!env) {
    throw new Error(
      'No UI adapter: wrap the app in <UiProvider components={…}> (the shell does this).',
    );
  }
  return env;
}

/** Untyped lookup; `useContract` adds the contract's type. */
export function useContractComponent(name: ContractName): ComponentType<Record<string, unknown>> {
  const components: Partial<Record<ContractName, unknown>> = useUiEnvironment().components;
  const component = components[name];
  if (!component) {
    throw new Error(`The UI adapter does not implement '${name}'.`);
  }
  return component as ComponentType<Record<string, unknown>>;
}

/** The adapter's implementation of one contract. */
export function useContract<K extends ContractName>(name: K): UiComponents[K] {
  const component: unknown = useContractComponent(name);
  return component as UiComponents[K]; // eslint-disable-line @typescript-eslint/no-unnecessary-type-assertion -- generic index access: the rule misreads it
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
