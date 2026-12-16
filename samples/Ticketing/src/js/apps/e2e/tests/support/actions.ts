import type { Browser, BrowserContext, Page } from '@playwright/test';
import { FakePspPage, HallsPage, SignInPage, OrderPage, PerformanceDetailPage, PerformanceListPage, SeatPickerPage } from './pages.js';

/** Layer 2: functional actions with a business meaning, built from page objects. */

/** A persona of personas.json: the fake identity provider signs them in without a password. */
export interface Persona {
  id: string;
}
export type Buyer = Persona;
export const bob: Buyer = { id: 'bob' };
export const carol: Buyer = { id: 'carol' };
/** The back office of acme-events. */
export const alice: Persona = { id: 'alice' };

/** A fresh browser context (own cookies): one person, one session. */
export async function newPerson(browser: Browser): Promise<{ context: BrowserContext; page: Page }> {
  // A context made by hand does not get the config's baseURL.
  const context = await browser.newContext({ baseURL: process.env['APP_URL'] ?? 'https://localhost:7180', ignoreHTTPSErrors: true });
  return { context, page: await context.newPage() };
}

/** Opens the app; the app sends an anonymous visitor through the BFF to the identity provider (the real OIDC code flow). */
export async function signIn(page: Page, persona: Persona, path = '/catalog'): Promise<void> {
  await page.goto(path);
  await new SignInPage(page).persona(persona.id).click();
  await page.waitForURL((url) => url.pathname.startsWith(path));
}

/** Creates a hall of one zone in the back office. */
export async function createHall(page: Page, hall: { name: string; zone: string; rows: number; seatsPerRow: number }): Promise<void> {
  const halls = new HallsPage(page);
  await halls.name.fill(hall.name);
  await halls.zone.fill(hall.zone);
  await halls.rows.fill(String(hall.rows));
  await halls.seatsPerRow.fill(String(hall.seatsPerRow));
  await halls.create.click();
}

/** From the public list to the seat map of the first performance on sale. Returns the seat picker's address. */
export async function openSeatPickerOfFirstPerformance(page: Page): Promise<string> {
  await new PerformanceListPage(page).performances.first().click();
  await new PerformanceDetailPage(page).chooseSeats.click();
  await page.waitForURL(/\/booking\/performances\//);
  await new SeatPickerPage(page).freeSeats.first().waitFor();
  return page.url();
}

/** Ticks the first free seat and returns its label (`A1`). */
export async function pickFirstFreeSeat(page: Page): Promise<string> {
  const seats = new SeatPickerPage(page);
  const box = seats.freeSeats.first();
  const label = (await box.getAttribute('name'))?.replace('seat-', '') ?? '';
  await box.check();
  return label;
}

export async function pickSeat(page: Page, label: string): Promise<void> {
  await new SeatPickerPage(page).seatByLabel(label).check();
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

export async function payAtPsp(page: Page): Promise<void> {
  await new FakePspPage(page).pay.click();
  await page.getByText(/This session is\s+paid/).waitFor();
}

export async function declineAtPsp(page: Page): Promise<void> {
  await new FakePspPage(page).decline.click();
  await page.getByText(/This session is\s+declined/).waitFor();
}
