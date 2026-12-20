import { defineFeature } from '@moderato-dev/shell';
import { discountCodesRoute, hallsRoute, paymentsRoute, performanceRoute, performancesRoute } from './routes.js';

export { backofficeMessages } from './i18n.js';
export { backofficeQueries } from './api/index.js';

/** The back office: halls, performances with price lists, discount codes, payments and refunds. Each entry needs its permission. */
export const backofficeFeature = defineFeature({
  id: 'backoffice',
  routes: [hallsRoute, performancesRoute, performanceRoute, discountCodesRoute, paymentsRoute],
  navigation: [
    { label: 'Halls', to: '/backoffice/halls', permission: 'catalog.halls.manage' },
    { label: 'Manage performances', to: '/backoffice/performances', permission: 'catalog.performances.manage' },
    { label: 'Discount codes', to: '/backoffice/discount-codes', permission: 'reservations.discounts.manage' },
    { label: 'Payments', to: '/backoffice/payments', permission: 'payments.read' },
  ],
});
