import type { Page } from '@playwright/test';
import { checkoutAndGoToPsp, holdSeats, openSeatPickerOfFirstPerformance, pickFirstFreeSeat, signIn, type Buyer } from './actions.js';

/** Layer 3: business flows. */

export interface Reservation {
  seat: string;
  seatPickerUrl: string;
  orderUrl: string;
}

/** A buyer signs in, picks the first free seat of the first performance on sale and holds it. */
export async function holdAFreeSeat(page: Page, buyer: Buyer): Promise<Reservation> {
  await signIn(page, buyer);
  const seatPickerUrl = await openSeatPickerOfFirstPerformance(page);
  const seat = await pickFirstFreeSeat(page);
  const orderUrl = await holdSeats(page);
  return { seat, seatPickerUrl, orderUrl };
}

/** Hold a seat, check out and arrive at the payment provider. */
export async function bookAndGoToPsp(page: Page, buyer: Buyer): Promise<Reservation> {
  const reservation = await holdAFreeSeat(page, buyer);
  await checkoutAndGoToPsp(page);
  return reservation;
}
