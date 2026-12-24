import type { I18n } from '@moderato-dev/i18n';
import type { UiComponents } from '@moderato-dev/ui-contracts';
import type { QueryClient } from '@tanstack/react-query';
import {
  createMemoryHistory,
  RouterProvider,
  type AnyRoute,
  type AnyRouter,
} from '@tanstack/react-router';
import type { ReactElement } from 'react';
import { configureApi, createShellQueryClient } from './api.js';
import type { BffAuth, User } from './auth.js';
import { parseRuntimeConfig } from './config.js';
import { createAppRouter, rootRoute, type Feature, type LayoutComponent } from './routing.js';
import { ShellProvider } from './shell-provider.js';

export interface TestAppOptions {
  features: readonly Feature[];
  components: UiComponents;
  /** Start address; default `/`. */
  path?: string;
  /** Answers the feature's API calls (a fake fetch, or MSW's `fetch`): `http://localhost` + the OpenAPI path (`/api/orders/42`). */
  fetch: (request: Request) => Promise<Response>;
  /** Signed-in user; permissions default to none. */
  user?: Omit<Partial<User>, 'permissions'> & { permissions?: Iterable<string> };
  i18n?: I18n;
  layout?: LayoutComponent;
}

/**
 * A feature's pages in the real shell (router, query client, providers) with a fake API and user:
 * `render(testApp({...}).element)`. No retries, so failures show at once.
 */
export interface TestApp {
  element: ReactElement;
  router: AnyRouter;
  queryClient: QueryClient;
}

export function testApp({
  features,
  components,
  path = '/',
  fetch,
  user,
  i18n,
  layout,
}: TestAppOptions): TestApp {
  configureApi({ baseUrl: 'http://localhost', fetch });
  const queryClient = createShellQueryClient();
  const defaults = queryClient.getDefaultOptions();
  queryClient.setDefaultOptions({ ...defaults, queries: { ...defaults.queries, retry: false } });
  const router = createAppRouter(
    rootRoute.addChildren(features.flatMap<AnyRoute>((f) => [...f.routes])),
    queryClient,
    {
      history: createMemoryHistory({ initialEntries: [path] }),
    },
  );
  const signedIn: User = {
    id: 'test-user',
    name: 'Test User',
    email: undefined,
    tenantId: undefined,
    tenantSlug: undefined,
    logoutUrl: '/bff/logout',
    ...user,
    permissions: new Set(user?.permissions ?? []),
  };
  const auth: BffAuth = {
    loadUser: () => Promise.resolve(signedIn),
    login: () => undefined,
    logout: () => undefined,
  };
  const element: ReactElement = (
    <ShellProvider
      config={parseRuntimeConfig({ apiBaseUrl: 'http://localhost', idleTimeoutMinutes: 0 })}
      auth={auth}
      queryClient={queryClient}
      components={components}
      navigate={(to) => void router.navigate({ to })}
      telemetry={() => undefined}
      {...(i18n ? { i18n } : {})}
      {...(layout ? { layout } : {})}
    >
      <RouterProvider router={router} />
    </ShellProvider>
  );
  return { element, router, queryClient };
}
