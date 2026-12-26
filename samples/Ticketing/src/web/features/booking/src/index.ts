import { defineFeature } from '@moderato-dev/shell';
import { myOrdersRoute, orderRoute, seatPickerRoute } from './routes.js';

export { bookingMessages } from './i18n.js';

export const bookingFeature = defineFeature({
  id: 'booking',
  routes: [seatPickerRoute, myOrdersRoute, orderRoute],
  navigation: [
    { label: 'My orders', to: '/booking/orders', permission: 'reservations.orders.place' },
  ],
});
