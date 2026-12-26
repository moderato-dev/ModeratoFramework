import type { SessionWatch, SessionWatchOptions } from './session.js';

const signedInPath = '/bff/signed-in';

const defaultIsStandaloneIos = (): boolean =>
  (navigator as Navigator & { standalone?: boolean }).standalone === true;

const thisPage = () => {
  const { pathname, search, hash } = window.location;
  return pathname + search + hash;
};

/**
 * Opens a sign-in although there may be a session; `reason` is the query of `/bff/signed-in` that says what it is for.
 * The page stays, except in an installed iOS app: there the sign-in comes back to it.
 */
export function signInOpener({
  auth,
  bffBaseUrl = '',
  open = (url) => void window.open(url, '_blank'),
  isStandaloneIos = defaultIsStandaloneIos,
}: SessionWatchOptions): (reason?: string, scheme?: string) => void {
  if (!auth) {
    return () => undefined;
  }
  return (reason, scheme) => {
    const returnUrl = reason ? `${signedInPath}?${reason}` : signedInPath;
    if (isStandaloneIos()) {
      auth.login(reason && `${returnUrl}&to=${encodeURIComponent(thisPage())}`, scheme);
      return;
    }
    const query = `returnUrl=${encodeURIComponent(returnUrl)}`;
    open(
      `${bffBaseUrl.replace(/\/$/, '')}/bff/login?${scheme ? `scheme=${encodeURIComponent(scheme)}&` : ''}${query}`,
    );
  };
}

/** The sign-in of the session-expired dialog and of the lock screen. */
export function signInActions(
  options: SessionWatchOptions,
): Pick<SessionWatch, 'signIn' | 'unlock'> {
  const openSignIn = signInOpener(options);
  return {
    signIn: () => {
      openSignIn();
    },
    unlock: () => {
      openSignIn('unlock=true');
    },
  };
}
