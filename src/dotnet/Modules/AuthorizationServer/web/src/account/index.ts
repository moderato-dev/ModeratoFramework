import { lazyPage, type AccountSection } from '@moderato-dev/shell';

/** For `accountPage([...])` of the identity module: the applications that work as the signed-in user. */
export const connectedApplicationsSection: AccountSection = {
  id: 'connected-applications',
  component: lazyPage(() => import('./ConnectedApplicationsCard.js'), 'ConnectedApplicationsCard'),
};

/** For `accountPage([...])`: the own personal keys, only for an app with `AllowPersonalKeys` on the server. */
export const personalKeysSection: AccountSection = {
  id: 'personal-keys',
  component: lazyPage(() => import('./PersonalKeysCard.js'), 'PersonalKeysCard'),
};
