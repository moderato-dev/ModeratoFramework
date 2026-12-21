/** Prices without a currency of their own (seat map, order list): ISO 4217. */
export const currency = 'EUR';

/** While the PSP takes the payment, the order changes under us (webhook): look again this often (ms). */
export const orderPollInterval = 2_000;

/** The payment is created after checkout through the outbox: look for it this often (ms). */
export const paymentPollInterval = 1_500;

/** Other buyers hold and buy seats meanwhile: refresh the seat map this often (ms). */
export const seatMapRefreshInterval = 15_000;
