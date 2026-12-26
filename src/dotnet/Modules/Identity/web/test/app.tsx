import { createI18n } from '@moderato-dev/i18n';
import { testApp } from '@moderato-dev/shell/testing';
import { useNavigation, type AccountSection } from '@moderato-dev/shell';
import type { ReactNode } from 'react';
import { accountPage, identityFeature, identityMessages } from '../src/index.js';

export const ada = {
  appUserId: '0193f000-0000-7000-8000-00000000000a',
  displayName: 'Ada Lovelace',
  isEnabled: true,
  lastSignInAt: '2026-12-24T09:30:00+00:00',
};
export const bob = {
  appUserId: '0193f000-0000-7000-8000-00000000000b',
  displayName: 'Bob Buyer',
  isEnabled: true,
  lastSignInAt: null,
};

export const fullAccess = {
  canRead: true,
  canDisable: true,
  canEnable: true,
  canEdit: true,
  canSetOneTimePassword: true,
  canResetTwoFactor: true,
  canInvite: true,
  canRemoveLogins: true,
  canMerge: true,
  canReadRoles: true,
  canReadSessions: true,
  canEndSessions: true,
  roles: [
    { role: 'admin', name: 'admin' },
    { role: 'teller', name: 'Teller' },
  ],
};

interface BackendOptions {
  access?: typeof fullAccess;
  /** The answer for one user who stays as they were. */
  refused?: { appUserId: string; code: string; detail: string };
}

/** Two users, as the API answers; blocking changes them. */
export function backend({ access = fullAccess, refused }: BackendOptions = {}) {
  let users = [ada, bob];
  const queries: unknown[] = [];
  const switched: { action: string; appUserIds: string[] }[] = [];
  const fetch = async (request: Request): Promise<Response> => {
    const { pathname } = new URL(request.url);
    if (pathname.endsWith('/users/access')) {
      return Response.json(access);
    }
    const body = JSON.parse(await request.text()) as { appUserIds: string[] };
    const action = /\/users\/(disable|enable)$/.exec(pathname)?.[1];
    if (action) {
      switched.push({ action, appUserIds: body.appUserIds });
      users = users.map((user) =>
        body.appUserIds.includes(user.appUserId) && user.appUserId !== refused?.appUserId
          ? { ...user, isEnabled: action === 'enable' }
          : user,
      );
      return Response.json({ refused: refused ? [refused] : [] });
    }
    queries.push(body);
    return Response.json({ items: users, page: 1, pageSize: 25, totalItems: 2, totalPages: 1 });
  };
  return { fetch, queries, switched };
}

// A card another module adds to the account page.
const OtherCard = () => <p data-testid="other-card">card</p>;

const Layout = ({ children }: { children: ReactNode }) => (
  <>
    <nav data-testid="menu">
      {useNavigation([identityFeature]).map(({ to }) => (
        <span key={to}>{to}</span>
      ))}
    </nav>
    {children}
  </>
);

export async function renderAt(
  path: string,
  {
    fetch = backend().fetch,
    permissions = ['identity.users.read'],
    sections = [{ id: 'other', component: OtherCard }],
  }: {
    fetch?: (request: Request) => Promise<Response>;
    permissions?: string[];
    sections?: readonly AccountSection[];
  } = {},
) {
  const i18n = await createI18n({ language: 'en', namespaces: [identityMessages] });
  return testApp({
    features: [identityFeature, accountPage(sections)],
    fetch,
    path,
    i18n,
    layout: Layout,
    user: { permissions },
  });
}
