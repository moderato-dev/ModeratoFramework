import type { QueryClient } from '@tanstack/react-query';
import {
  createRootRouteWithContext,
  Outlet,
  Router,
  useParams,
  useSearch,
  type AnyRoute,
  type RouterHistory,
} from '@tanstack/react-router';
import { Button, EmptyState } from '@moderato-dev/ui-contracts';
import { createContext, createElement, use, type ComponentType, type ReactNode } from 'react';
import { usePermissions } from './auth-react.js';
import { useShell } from './context.js';
import { ProblemView } from './errors.js';

export interface ShellRouterContext {
  queryClient: QueryClient;
}

export type LayoutComponent = ComponentType<{ children: ReactNode }>;
export const LayoutContext = createContext<LayoutComponent>(({ children }) => children);

function ShellRoot() {
  return createElement(use(LayoutContext), null, <Outlet />);
}

function PageNotFound() {
  const { messages } = useShell();
  return (
    <EmptyState
      title={messages.pageNotFound.title}
      description={messages.pageNotFound.body}
      action={
        <Button
          onPress={() => {
            window.location.assign('/');
          }}
        >
          {messages.pageNotFound.home}
        </Button>
      }
    />
  );
}

/**
 * The root of every Moderato app. Features hang their routes under it with
 * `createRoute({ getParentRoute: () => rootRoute, path: 'accounts', component: lazyRouteComponent(...) })`,
 * so links between features are type-checked once the app registers its router.
 */
export const rootRoute = createRootRouteWithContext<ShellRouterContext>()({
  component: ShellRoot,
  notFoundComponent: PageNotFound,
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

export interface NavigationItem {
  /** The fallback and the English label. */
  label: string;
  /** Key of the label in `namespace`: the app's layout translates it (`i18n.t(labelKey, { ns: namespace })`) so the navigation follows the language. */
  labelKey?: string;
  namespace?: string;
  to: string;
  /** Shown only to users with this permission. */
  permission?: string;
}

export const defineFeature = <const R extends readonly AnyRoute[]>(
  feature: Feature<R>,
): Feature<R> => feature;

/** Every feature's routes, flattened for `rootRoute.addChildren`. */
export const routesOf = <const F extends readonly Feature[]>(
  features: F,
): F[number]['routes'][number][] => features.flatMap((f) => [...f.routes]);

/** The navigation entries the current user may see (without sign-in: all of them). */
export function useNavigation(features: readonly Feature[]): NavigationItem[] {
  const permissions = usePermissions();
  return features
    .flatMap((f) => f.navigation ?? [])
    .filter(
      (item) =>
        item.permission === undefined || permissions === 'all' || permissions.has(item.permission),
    );
}

/** The router with the shell's defaults: route error boundary, preload on intent, scroll restoration. */
export function createAppRouter<T extends AnyRoute>(
  routeTree: T,
  queryClient: QueryClient,
  options: { history?: RouterHistory } = {},
): Router<T> {
  return new Router({
    routeTree,
    ...options,
    context: { queryClient },
    defaultPreload: 'intent',
    defaultPreloadStaleTime: 0,
    scrollRestoration: true,
    defaultErrorComponent: ({ error, reset }) => <ProblemView error={error} onRetry={reset} />,
  });
}
