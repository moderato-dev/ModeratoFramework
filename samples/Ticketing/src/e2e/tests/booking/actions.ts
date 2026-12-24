import type { Page } from '@playwright/test';
import { openFirstPerformance } from '../catalog/actions.js';
import { signIn } from '../shared/sign-in.js';
import type { Buyer } from '../shared/personas.js';
import { OrderPage } from './pages/OrderPage.js';
import { SeatPickerPage } from './pages/SeatPickerPage.js';

export interface Reservation {
  seat: string;
  seatPickerUrl: string;
  orderUrl: string;
}

export async function openSeatPickerOfFirstPerformance(page: Page): Promise<string> {
  await (await openFirstPerformance(page)).chooseSeats.click();
  await page.waitForURL(/\/booking\/performances\//);
  await new SeatPickerPage(page).freeSeats.first().waitFor();
  return page.url();
}

export async function pickFirstFreeSeat(page: Page): Promise<string> {
  const box = new SeatPickerPage(page).freeSeats.first();
  const label = (await box.getAttribute('data-testid'))?.replace('seat-', '') ?? '';
  await box.click();
  return label;
}

export async function pickSeat(page: Page, label: string): Promise<void> {
  await new SeatPickerPage(page).seat(label).click();
}

export async function holdSeats(page: Page): Promise<string> {
  await new SeatPickerPage(page).hold.click();
  await page.waitForURL(/\/booking\/orders\/[0-9a-f-]+$/);
  return page.url();
}

export async function checkoutAndGoToPsp(page: Page): Promise<void> {
  const order = new OrderPage(page);
  await order.checkout.click();
  await order.payLink.click();
  await page.waitForURL(/\/sessions\//);
}

export async function holdAFreeSeat(page: Page, buyer: Buyer): Promise<Reservation> {
  await signIn(page, buyer);
  const seatPickerUrl = await openSeatPickerOfFirstPerformance(page);
  const seat = await pickFirstFreeSeat(page);
  const orderUrl = await holdSeats(page);
  return { seat, seatPickerUrl, orderUrl };
}

export async function bookAndGoToPsp(page: Page, buyer: Buyer): Promise<Reservation> {
  const reservation = await holdAFreeSeat(page, buyer);
  await checkoutAndGoToPsp(page);
  return reservation;
}
