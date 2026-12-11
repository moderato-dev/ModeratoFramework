import type { Browser, BrowserContext, Page } from '@playwright/test';
import { FakePspPage, KeycloakLoginPage, OrderPage, PerformanceDetailPage, PerformanceListPage, SeatPickerPage } from './pages.js';

/** Layer 2: functional actions with a business meaning, built from page objects. */

export interface Buyer {
  username: string;
  password: string;
}
export const bob: Buyer = { username: 'bob', password: 'bob' };
export const carol: Buyer = { username: 'carol', password: 'carol' };

/** A fresh browser context (own cookies): one person, one session. */
export async function newPerson(browser: Browser): Promise<{ context: BrowserContext; page: Page }> {
  // A context made by hand does not get the config's baseURL.
  const context = await browser.newContext({ baseURL: process.env['APP_URL'] ?? 'https://localhost:7180', ignoreHTTPSErrors: true });
  return { context, page: await context.newPage() };
}

/** Opens the app; the app sends an anonymous visitor through the BFF to Keycloak. */
export async function signIn(page: Page, buyer: Buyer, path = '/catalog'): Promise<void> {
  await page.goto(path);
  const login = new KeycloakLoginPage(page);
  await login.username.fill(buyer.username);
  await login.password.fill(buyer.password);
  await login.submit.click();
  await page.waitForURL((url) => url.pathname.startsWith(path));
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
