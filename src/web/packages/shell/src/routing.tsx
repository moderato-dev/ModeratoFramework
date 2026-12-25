import type { ApiProblem } from '@moderato-dev/api';
import { useQueries, type QueryClient } from '@tanstack/react-query';
import {
  CatchNotFound,
  createRootRouteWithContext,
  Outlet,
  Router,
  useParams,
  useSearch,
  type AnyRoute,
  type RouterHistory,
} from '@tanstack/react-router';
import { createContext, createElement, use, type ComponentType, type ReactNode } from 'react';
import { usePermissions } from './use-auth.js';
import { RouteNotFound } from './route-not-found.js';
import { RouteProblem } from './route-problem.js';

export interface ShellRouterContext {
  queryClient: QueryClient;
}

export type LayoutComponent = ComponentType<{ children: ReactNode }>;
export const LayoutContext = createContext<LayoutComponent>(({ children }) => children);

function ShellRoot() {
  // A 404 thrown while a page renders would otherwise reach the root's boundary, which replaces the layout too.
  return createElement(
    use(LayoutContext),
    null,
    <CatchNotFound fallback={(error) => <RouteNotFound {...(error as Partial<ApiProblem>)} />}>
      <Outlet />
    </CatchNotFound>,
  );
}

/**
 * The root of every Moderato app. Features hang their routes under it with
 * `createRoute({ getParentRoute: () => rootRoute, path: 'accounts', component: lazyPage(...) })`,
 * so links between features are type-checked once the app registers its router.
 */
export const rootRoute = createRootRouteWithContext<ShellRouterContext>()({
  component: ShellRoot,
  notFoundComponent: RouteNotFound,
});

/**
 * A route's validated search params, typed from the route itself: a feature package has no registered
 * router (the app registers it), so `route.useSearch()` would be untyped there.
 */
export function useRouteSearch<R extends AnyRoute>(route: R): R['types']['fullSearchSchema'] {
  return useSearch({ from: route.id as never }) as R['types']['fullSearchSchema'];
}

/** A route's path params, typed from the route itself (see `useRouteSearch`). */
export function useRouteParams<R extends AnyRoute>(route: R): R['types']['allParams'] {
  return useParams({ from: route.id as never }) as R['types']['allParams'];
}

/** A feature: its routes (lazy pages) and the navigation entries it contributes. */
export interface Feature<R extends readonly AnyRoute[] = readonly AnyRoute[]> {
  id: string;
  routes: R;
  navigation?: readonly NavigationItem[];
}

/** One permission, or a function when one of several is enough. */
export type RequiredPermission = string | ((granted: ReadonlySet<string>) => boolean);

export interface NavigationItem {
  /** The fallback and the English label. */
  label: string;
  /** Key of the label in `namespace`: the app's layout translates it (`i18n.t(labelKey, { ns: namespace })`) so the navigation follows the language. */
  labelKey?: string;
  namespace?: string;
  to: string;
  /** Shown only to users with this permission. */
  permission?: RequiredPermission;
  /** Asked once when `permission` says no: for a right a user can also have on one unit, which their permissions do not tell. No answer is a no. */
  isAllowed?: () => Promise<boolean>;
}

export const defineFeature = <const R extends readonly AnyRoute[]>(
  feature: Feature<R>,
): Feature<R> => feature;

/** Every feature's routes, flattened for `rootRoute.addChildren`. */
export const routesOf = <const F extends readonly Feature[]>(
  features: F,
): F[number]['routes'][number][] => features.flatMap((f) => [...f.routes]);

/** Whether the user has the permission; without sign-in (`'all'`) or without a permission to have: yes. */
export function isGranted(
  permission: RequiredPermission | undefined,
  granted: ReadonlySet<string> | 'all',
): boolean {
  if (permission === undefined || granted === 'all') {
    return true;
  }

  return typeof permission === 'string' ? granted.has(permission) : permission(granted);
}

/** What `useAllowed` needs of an item: where it leads, the permission and the question for a right on one unit. */
export interface AllowedItem {
  to: string;
  permission?: RequiredPermission | undefined;
  isAllowed?: (() => Promise<boolean>) | undefined;
}

/** The items the current user may see: by permission, else by the answer of `isAllowed` (asked once, per address). */
export function useAllowed<T extends AllowedItem>(items: readonly T[]): T[] {
  const permissions = usePermissions();
  const isShown = ({ permission }: T) => isGranted(permission, permissions);
  const asked = items.filter((item) => item.isAllowed && !isShown(item));
  const answers = useQueries({
    queries: asked.map(({ to, isAllowed }) => ({
      queryKey: ['moderato', 'navigation', to],
      queryFn: () => isAllowed?.() ?? false,
      staleTime: Infinity,
      retry: false,
      throwOnError: false,
    })),
  });
  return items.filter((item) => isShown(item) || answers[asked.indexOf(item)]?.data === true);
}

/** The navigation entries the current user may see (without sign-in: all of them). */
export function useNavigation(features: readonly Feature[]): NavigationItem[] {
  return useAllowed(features.flatMap((f) => f.navigation ?? []));
}

// Else the next page shows a cached error again instead of asking the API.
function forgetFailed(queryClient: QueryClient): void {
  queryClient.removeQueries({
    type: 'inactive',
    predicate: ({ state }) => state.status === 'error' && state.data === undefined,
  });
}

/** The router with the shell's defaults: route error boundary, preload on intent, scroll restoration. */
export function createAppRouter<T extends AnyRoute>(
  routeTree: T,
  queryClient: QueryClient,
  options: { history?: RouterHistory } = {},
): Router<T> {
  const router = new Router({
    routeTree,
    ...options,
    context: { queryClient },
    defaultPreload: 'intent',
    defaultPreloadStaleTime: 0,
    scrollRestoration: true,
    defaultErrorComponent: RouteProblem,
  });
  // Also a retry (`invalidate`). Not when a query fails: a suspended page has no observer, so its query looks unused.
  router.subscribe('onBeforeNavigate', () => {
    forgetFailed(queryClient);
  });
  return router;
}
