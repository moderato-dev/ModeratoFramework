import { defineFeature, type AdminPart } from '@moderato-dev/shell';
import {
  discountCodesRoute,
  hallsRoute,
  paymentsRoute,
  performanceRoute,
  performancesRoute,
  venueRoute,
} from './routes.js';

export { backofficeMessages } from './i18n.js';
export { orderSettingsSection, platformOrderSettingsSection } from './settings/index.js';

/**
 * For `adminArea([...])`: the settings of the venue (its name). Only behind a venue's address, for who manages that
 * venue: the permission counts for the unit of the address, and an organisation admin has it everywhere.
 */
export const venueAdminPart: AdminPart = {
  id: 'venue',
  label: 'Venue',
  labelKey: 'venue.title',
  namespace: 'backoffice',
  description: { label: 'Name of this venue.', labelKey: 'venue.description' },
  to: '/venue',
  permission: (granted) =>
    granted.has('catalog.venues.manage') && /^\/v\/[^/]+/.test(globalThis.location.pathname),
};

export const backofficeFeature = defineFeature({
  id: 'backoffice',
  routes: [
    venueRoute,
    hallsRoute,
    performancesRoute,
    performanceRoute,
    discountCodesRoute,
    paymentsRoute,
  ],
  navigation: [
    { label: 'Halls', to: '/backoffice/halls', permission: 'catalog.halls.manage' },
    {
      label: 'Manage performances',
      to: '/backoffice/performances',
      permission: 'catalog.performances.manage',
    },
    {
      label: 'Discount codes',
      to: '/backoffice/discount-codes',
      permission: 'reservations.discounts.manage',
    },
    { label: 'Payments', to: '/backoffice/payments', permission: 'payments.read' },
  ],
});
