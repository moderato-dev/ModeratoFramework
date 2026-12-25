import { appFetch, defineFeature, type AdminPart } from '@moderato-dev/shell';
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

const isBehindVenue = () => /^\/v\/[^/]+/.test(globalThis.location.pathname);

/**
 * For `adminArea([...])`: the settings of the venue (its name). Only behind a venue's address, for who manages that
 * venue. A venue admin has the right on their venue only, which their permissions do not tell: the server answers for
 * the venue of the address (`GET /venues/access`).
 */
export const venueAdminPart: AdminPart = {
  id: 'venue',
  label: 'Venue',
  labelKey: 'venue.title',
  namespace: 'backoffice',
  description: { label: 'Name of this venue.', labelKey: 'venue.description' },
  to: '/venue',
  permission: (granted) => granted.has('catalog.venues.manage') && isBehindVenue(),
  isAllowed: async () =>
    isBehindVenue() &&
    (await appFetch<{ canManage: boolean }>('/api/catalog/venues/access')).canManage,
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
