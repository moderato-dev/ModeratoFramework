import { createAppRouter, createShellQueryClient, rootRoute, routesOf } from '@moderato-dev/shell';
import { features } from './features.js';

export const queryClient = createShellQueryClient();
export const routeTree = rootRoute.addChildren(routesOf(features));
export const router = createAppRouter(routeTree, queryClient);

// Type-safe links and search params across the app's features.
declare module '@tanstack/react-router' {
  interface Register {
    router: typeof router;
  }
}
