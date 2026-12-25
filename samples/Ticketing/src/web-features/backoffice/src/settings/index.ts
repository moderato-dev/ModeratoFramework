import { lazyPage, type SettingsSection } from '@moderato-dev/shell';

const labels = {
  label: 'Orders',
  labelKey: 'settings.orders',
  namespace: 'backoffice',
  description: { label: 'Seats per order', labelKey: 'settings.orders.description' },
};

/** For `tenantSettings([...])`: what the organisation chose. */
export const orderSettingsSection: SettingsSection = {
  ...labels,
  id: 'orders',
  permission: 'reservations.settings.manage-tenant',
  component: lazyPage(
    () => import('./OrderSettingsSection/OrderSettingsSection.js'),
    'OrderSettingsSection',
  ),
};

/** For `platformSettings([...])`: the default of every organisation, its limit and its lock. */
export const platformOrderSettingsSection: SettingsSection = {
  ...labels,
  id: 'orders',
  permission: 'reservations.settings.manage-platform',
  component: lazyPage(
    () => import('./PlatformOrderSettingsSection/PlatformOrderSettingsSection.js'),
    'PlatformOrderSettingsSection',
  ),
};
