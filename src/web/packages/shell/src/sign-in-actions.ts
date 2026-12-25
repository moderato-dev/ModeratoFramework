import type { SessionWatch, SessionWatchOptions } from './session.js';

const signedInPath = '/bff/signed-in';
const unlockedPath = `${signedInPath}?unlock=true`;

const defaultIsStandaloneIos = (): boolean =>
  (navigator as Navigator & { standalone?: boolean }).standalone === true;

/** The sign-in of the session-expired dialog and of the lock screen: the page stays, except in an installed iOS app. */
export function signInActions({
  auth,
  bffBaseUrl = '',
  open = (url) => void window.open(url, '_blank'),
  isStandaloneIos = defaultIsStandaloneIos,
}: SessionWatchOptions): Pick<SessionWatch, 'signIn' | 'unlock'> {
  if (!auth) {
    return { signIn: () => undefined, unlock: () => undefined };
  }
  const openLogin = (returnUrl: string) => {
    open(`${bffBaseUrl.replace(/\/$/, '')}/bff/login?returnUrl=${encodeURIComponent(returnUrl)}`);
  };
  return {
    signIn() {
      if (isStandaloneIos()) {
        auth.login();
      } else {
        openLogin(signedInPath);
      }
    },
    unlock() {
      if (isStandaloneIos()) {
        const { pathname, search, hash } = window.location;
        auth.login(`${unlockedPath}&to=${encodeURIComponent(pathname + search + hash)}`);
      } else {
        openLogin(unlockedPath);
      }
    },
  };
}
