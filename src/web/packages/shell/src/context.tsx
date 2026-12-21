import { createContext, use } from 'react';
import type { BffAuth, User } from './auth.js';
import type { RuntimeConfig } from './config.js';
import type { ShellMessages } from './messages.js';
import type { SessionWatch } from './session.js';
import type { TelemetrySink } from './telemetry.js';

export interface ShellContextValue {
  config: RuntimeConfig;
  /** The BFF client; `false` in an app without sign-in (ADR-0036 `none`). */
  auth: BffAuth | false;
  messages: ShellMessages;
  /** Whether the session is gone (the session-expired dialog); inert without sign-in. */
  session: SessionWatch;
  telemetry: TelemetrySink;
}

export const ShellContext = createContext<ShellContextValue | null>(null);

export function useShell(): ShellContextValue {
  const value = use(ShellContext);
  if (!value) {
    throw new Error('useShell needs the ShellProvider (startApp renders it).');
  }
  return value;
}

/** The runtime config; app-specific settings are `unknown` until the app validates them. */
export const useRuntimeConfig = (): RuntimeConfig => useShell().config;

export interface AuthContextValue {
  user: User;
  logout: () => void;
}

export const AuthContext = createContext<AuthContextValue | null>(null);
