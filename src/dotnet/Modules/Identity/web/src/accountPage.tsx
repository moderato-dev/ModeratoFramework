import {
  defineFeature,
  lazyPage,
  loadFile,
  rootRoute,
  type AccountSection,
} from '@moderato-dev/shell';
import { createRoute } from '@tanstack/react-router';

const Page = lazyPage(() => import('./pages/AccountPage/AccountPage.js'), 'AccountPage');

/** The own account of every user: `/my-account` (`/account` is the sign-in bundle), with the sections of other modules under it, in this order. Only for an app that has `AddAccountPage` on the server. */
export function accountPage(sections: readonly AccountSection[]) {
  const route = createRoute({
    getParentRoute: () => rootRoute,
    path: 'my-account',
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
    component: () => <Page sections={sections} />,
  });
  return defineFeature({
    id: 'identity-account',
    routes: [route],
    navigation: [
      { label: 'Account', labelKey: 'account.title', namespace: 'identity', to: '/my-account' },
    ],
  });
}
