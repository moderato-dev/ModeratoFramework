import { createRoute } from '@tanstack/react-router';
import { lazyPage } from '../lazy-page.js';
import { defineFeature, isGranted, rootRoute } from '../routing.js';
import { shellNamespace } from '../shell-i18n.js';
import type { SettingsPlace, SettingsSection } from './settings-section.js';

export type { SettingsSection } from './settings-section.js';

const pageOf = (place: SettingsPlace) =>
  lazyPage(async () => {
    const { SettingsPage } = await import('./settings-page.js');
    return { SettingsPage: () => <SettingsPage place={place} /> };
  }, 'SettingsPage');

const preloadIn =
  ({ sections }: SettingsPlace) =>
  async ({ params }: { params: { section: string } }): Promise<void> => {
    await sections.find(({ id }) => id === params.section)?.component.preload?.();
  };

const navigationTo = ({ to, title, sections }: SettingsPlace, label: string) => [
  {
    label,
    labelKey: `settings.${title}`,
    namespace: shellNamespace,
    to,
    permission: (granted: ReadonlySet<string>) =>
      sections.some(({ permission }) => isGranted(permission, granted)),
  },
];

/**
 * The settings of an organisation at `/settings`: the sections the app lists, in this order. An admin sees those they
 * have the permission for; without one there is no navigation entry. In an app without tenants: `platformSettings`.
 */
export function tenantSettings(sections: readonly SettingsSection[]) {
  const place: SettingsPlace = { to: '/settings', title: 'title', sections };
  const component = pageOf(place);
  return defineFeature({
    id: 'settings',
    routes: [
      createRoute({ getParentRoute: () => rootRoute, path: 'settings', component }),
      createRoute({
        getParentRoute: () => rootRoute,
        path: 'settings/$section',
        loader: preloadIn(place),
        component,
      }),
    ],
    navigation: navigationTo(place, 'Settings'),
  });
}

/** The settings of the platform at `/platform-settings`: the defaults, limits and locks for every organisation. */
export function platformSettings(sections: readonly SettingsSection[]) {
  const place: SettingsPlace = { to: '/platform-settings', title: 'platformTitle', sections };
  const component = pageOf(place);
  return defineFeature({
    id: 'platform-settings',
    routes: [
      createRoute({ getParentRoute: () => rootRoute, path: 'platform-settings', component }),
      createRoute({
        getParentRoute: () => rootRoute,
        path: 'platform-settings/$section',
        loader: preloadIn(place),
        component,
      }),
    ],
    navigation: navigationTo(place, 'Platform settings'),
  });
}
