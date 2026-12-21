import type { Page } from '@playwright/test';
import { openFirstPerformance } from '../catalog/actions.js';
import { signIn } from '../shared/sign-in.js';
import type { Buyer } from '../shared/personas.js';
import { OrderPage } from './pages/OrderPage.js';
import { SeatPickerPage } from './pages/SeatPickerPage.js';

/** Layers 2 and 3: the actions and flows of booking. */

export interface Reservation {
  seat: string;
  seatPickerUrl: string;
  orderUrl: string;
}

/** From the public list to the seat map of the first performance on sale. Returns the seat picker's address. */
export async function openSeatPickerOfFirstPerformance(page: Page): Promise<string> {
  await (await openFirstPerformance(page)).chooseSeats.click();
  await page.waitForURL(/\/booking\/performances\//);
  await new SeatPickerPage(page).freeSeats.first().waitFor();
  return page.url();
}

/** Ticks the first free seat and returns its label (`A1`). */
export async function pickFirstFreeSeat(page: Page): Promise<string> {
  const box = new SeatPickerPage(page).freeSeats.first();
  const label = (await box.getAttribute('name'))?.replace('seat-', '') ?? '';
  await box.check();
  return label;
}

export async function pickSeat(page: Page, label: string): Promise<void> {
  await new SeatPickerPage(page).seat(label).check();
}

/** Holds the ticked seats; resolves when the order page is shown. Returns the order's address. */
export async function holdSeats(page: Page): Promise<string> {
  await new SeatPickerPage(page).hold.click();
  await page.waitForURL(/\/booking\/orders\/[0-9a-f-]+$/);
  return page.url();
}

/** Checks out with the prefilled buyer details and follows the link to the payment provider. */
export async function checkoutAndGoToPsp(page: Page): Promise<void> {
  const order = new OrderPage(page);
  await order.checkout.click();
  await order.payLink.click();
  await page.waitForURL(/\/sessions\//);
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
