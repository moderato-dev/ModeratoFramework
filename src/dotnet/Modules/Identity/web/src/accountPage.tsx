import {
  defineFeature,
  lazyPage,
  loadFile,
  rootRoute,
  type AccountSection,
} from '@moderato-dev/shell';
import { createRoute, useSearch } from '@tanstack/react-router';
import { z } from 'zod/mini';
import { loginResults } from './lib/loginResults.js';

const Page = lazyPage(() => import('./pages/AccountPage/AccountPage.js'), 'AccountPage');

// Another text in the address shows nothing.
const accountSearch = z.object({ login: z.catch(z.optional(z.enum(loginResults)), undefined) });

/** The own account of every user: `/my-account` (`/account` is the sign-in bundle), with the sections of other modules under it, in this order. Only for an app that has `AddAccountPage` on the server. */
export function accountPage(sections: readonly AccountSection[]) {
  const route = createRoute({
    getParentRoute: () => rootRoute,
    path: 'my-account',
    validateSearch: accountSearch,
    loader: async ({ context }) => {
      const pageFile = Page.preload?.();
      const { getOwnAccount, listOwnSessions } = await loadFile(() => import('./queries.js'));
      return Promise.all([
        pageFile,
        context.queryClient.query({ ...getOwnAccount(), staleTime: 'static' }),
        context.queryClient.query({
          ...listOwnSessions({ page: 1, isOpen: true }),
          staleTime: 'static',
        }),
      ]);
    },
    component: function OwnAccount() {
      const { login } = accountSearch.parse(useSearch({ strict: false }));
      return <Page sections={sections} loginResult={login} />;
    },
  });
  return defineFeature({
    id: 'identity-account',
    routes: [route],
    navigation: [
      { label: 'Account', labelKey: 'account.title', namespace: 'identity', to: '/my-account' },
    ],
  });
}
