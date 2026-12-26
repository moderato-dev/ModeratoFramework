import type { BffAuth, User } from './auth.js';
import { defaultChannel, type SessionChannel } from './session-channel.js';
import { signInActions } from './sign-in-actions.js';
import { createStepUpWatch, type StepUpWatch } from './step-up.js';
import { isSameUser } from './user-query.js';

export interface SessionWatchOptions {
  /** The BFF client, or `false` (no sign-in): the watch then does nothing. */
  auth: BffAuth | false;
  bffBaseUrl?: string;
  /** The tenant's path (`/t/acme`): a sign-out there says nothing about the tabs of another tenant. */
  tenantBase?: string;
  /** Default `new BroadcastChannel('moderato-session')`; absent in old browsers: tabs then find out on their next check. */
  createChannel?: () => SessionChannel | undefined;
  /** Opens the sign-in in a new tab; default `window.open`. */
  open?: (url: string) => void;
  /** An installed iOS web app: a new tab opens outside its cookie jar. Default `navigator.standalone`. */
  isStandaloneIos?: () => boolean;
}

// What the browser may measure too much for the age of a sign-in: whole seconds and a slow answer.
const signedInToleranceMs = 5000;

/** Knows whether the session is gone; the session-expired dialog shows while it is (ADR-0047). */
export interface SessionWatch {
  isExpired: () => boolean;
  subscribe: (listener: () => void) => () => void;
  /** Called when a sign-in in another tab (or a check) brought the session back, or a check found another user or tenant than the one shown. */
  onSignedIn: (listener: (user: User) => void) => () => void;
  /** The API answered 401, or another tab signed out. */
  expire: () => void;
  /** `GET /bff/user`: no session → expired; a session → closes the dialog; a network error is offline, not signed out. */
  check: () => Promise<void>;
  /** The dialog's "Sign in": a new tab (the page and its form stay), in an iOS standalone app the same window. */
  signIn: () => void;
  /** The lock screen's "Sign in": as `signIn`, and the user signs in again although the session is still there. */
  unlock: () => void;
  /** The extra sign-in step the API asks for while the session goes on. */
  stepUp: StepUpWatch;
  /** Tell the other tabs this one signs out (they show the dialog). */
  announceSignOut: () => void;
  /**
   * Starts the checks (tab visible, back online) and the channel; returns the stop function.
   * `getShownUser`: the user on screen, which every check compares with the session's user.
   */
  start: (getShownUser?: () => User | null | undefined) => () => void;
}

export function createSessionWatch({
  auth,
  bffBaseUrl = '',
  tenantBase = '',
  createChannel = defaultChannel,
  open,
  isStandaloneIos,
}: SessionWatchOptions): SessionWatch {
  const signedOut = `signed-out${tenantBase}` as const;
  const listeners = new Set<() => void>();
  const stepUp = createStepUpWatch({ auth, bffBaseUrl, open, isStandaloneIos });
  const signedInListeners = new Set<(user: User) => void>();
  let expired = false;
  let channel: SessionChannel | undefined;
  const set = (value: boolean) => {
    if (expired === value) {
      return;
    }
    expired = value;
    for (const listener of listeners) {
      listener();
    }
  };
  const signedIn = (user: User) => {
    set(false);
    stepUp.close();
    for (const listener of signedInListeners) {
      listener(user);
    }
  };
  // A newer check supersedes an older one still in flight, so a stale answer cannot undo a sign-in.
  let latestCheck = 0;
  let reloadUser = false;
  let shownUser: () => User | null | undefined = () => undefined;
  // An ordinary sign-in in another tab posts no message: only the comparison finds it.
  const isNewSignIn = (user: User) => {
    const shown = shownUser();
    return shown
      ? !isSameUser(shown, user) ||
          (user.signedInAt ?? 0) > (shown.signedInAt ?? 0) + signedInToleranceMs
      : false;
  };
  const check = async () => {
    if (!auth) {
      return;
    }
    const id = ++latestCheck;
    try {
      const user = await auth.loadUser();
      if (id !== latestCheck) {
        return;
      }
      if (user === null) {
        set(true);
      } else if (expired || reloadUser || isNewSignIn(user)) {
        reloadUser = false;
        signedIn(user);
      }
    } catch {
      // Network error or a failing server: offline is not signed out, and the next check tries again.
      // The signed-in message this check was for is not carried over to a later, unrelated check.
      if (id === latestCheck) {
        reloadUser = false;
      }
    }
  };
  return {
    isExpired: () => expired,
    subscribe(listener) {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
    onSignedIn(listener) {
      signedInListeners.add(listener);
      return () => signedInListeners.delete(listener);
    },
    expire() {
      if (!auth) {
        return;
      }
      latestCheck++;
      set(true);
    },
    check,
    ...signInActions({ auth, bffBaseUrl, open, isStandaloneIos }),
    stepUp,
    announceSignOut() {
      channel?.postMessage(signedOut);
    },
    start(getShownUser = () => undefined) {
      if (!auth) {
        return () => undefined;
      }
      shownUser = getShownUser;
      const onVisible = () => {
        if (document.visibilityState === 'visible') {
          void check();
        }
      };
      const onOnline = () => void check();
      document.addEventListener('visibilitychange', onVisible);
      window.addEventListener('online', onOnline);
      channel = createChannel();
      channel?.addEventListener('message', (event) => {
        // Never trusted as such: only a user coming back from /bff/user closes the dialog (a crafted link to /bff/signed-in must not).
        if (event.data === 'signed-in') {
          reloadUser = true;
          void check();
        } else if (event.data === signedOut) {
          latestCheck++;
          set(true);
        }
      });
      return () => {
        document.removeEventListener('visibilitychange', onVisible);
        window.removeEventListener('online', onOnline);
        channel?.close();
        channel = undefined;
      };
    },
  };
}
