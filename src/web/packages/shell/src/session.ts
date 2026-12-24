import type { BffAuth, User } from './auth.js';
import { isSameUser } from './user-query.js';

/** The channel the tabs of an app share about the session; `/bff/signed-in` posts `signed-in` on it (ADR-0047). */
export const sessionChannelName = 'moderato-session';

export type SessionMessage = 'signed-in' | 'signed-out';

/** The part of `BroadcastChannel` the watch uses (tests pass a fake). */
export interface SessionChannel {
  postMessage(message: SessionMessage): void;
  addEventListener(type: 'message', listener: (event: MessageEvent<unknown>) => void): void;
  close(): void;
}

export interface SessionWatchOptions {
  /** The BFF client, or `false` (no sign-in): the watch then does nothing. */
  auth: BffAuth | false;
  bffBaseUrl?: string;
  /** Default `new BroadcastChannel('moderato-session')`; absent in old browsers: tabs then find out on their next check. */
  createChannel?: () => SessionChannel | undefined;
  /** Opens the sign-in in a new tab; default `window.open`. */
  open?: (url: string) => void;
  /** An installed iOS web app: a new tab opens outside its cookie jar. Default `navigator.standalone`. */
  isStandaloneIos?: () => boolean;
}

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
  /** Tell the other tabs this one signs out (they show the dialog). */
  announceSignOut: () => void;
  /**
   * Starts the checks (tab visible, back online) and the channel; returns the stop function.
   * `getShownUser`: the user on screen, which every check compares with the session's user.
   */
  start: (getShownUser?: () => User | null | undefined) => () => void;
}

const defaultChannel = (): SessionChannel | undefined =>
  typeof BroadcastChannel === 'undefined' ? undefined : new BroadcastChannel(sessionChannelName);

const defaultIsStandaloneIos = (): boolean =>
  (navigator as Navigator & { standalone?: boolean }).standalone === true;

export function createSessionWatch({
  auth,
  bffBaseUrl = '',
  createChannel = defaultChannel,
  open = (url) => void window.open(url, '_blank'),
  isStandaloneIos = defaultIsStandaloneIos,
}: SessionWatchOptions): SessionWatch {
  const listeners = new Set<() => void>();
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
    for (const listener of signedInListeners) {
      listener(user);
    }
  };
  // A newer check supersedes an older one still in flight, so a stale answer cannot undo a sign-in.
  let latestCheck = 0;
  let reloadUser = false;
  let shownUser: () => User | null | undefined = () => undefined;
  // An ordinary sign-in in another tab posts no message: only the comparison finds it.
  const isSomeoneElse = (user: User) => {
    const shown = shownUser();
    return shown ? !isSameUser(shown, user) : false;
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
      } else if (expired || reloadUser || isSomeoneElse(user)) {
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
    signIn() {
      if (!auth) {
        return;
      }
      if (isStandaloneIos()) {
        auth.login();
      } else {
        open(
          `${bffBaseUrl.replace(/\/$/, '')}/bff/login?returnUrl=${encodeURIComponent('/bff/signed-in')}`,
        );
      }
    },
    announceSignOut() {
      channel?.postMessage('signed-out');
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
        } else if (event.data === 'signed-out') {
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
