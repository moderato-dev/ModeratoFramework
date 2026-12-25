import type { Locator, Page } from '@playwright/test';

export class FakePspPage {
  readonly pay: Locator;
  readonly decline: Locator;

  constructor(page: Page) {
    this.pay = page.getByTestId('psp-pay');
    this.decline = page.getByTestId('psp-decline');
  }
}

// The provider sends the buyer back to the order.
export async function payAtPsp(page: Page, orderUrl: string): Promise<void> {
  await new FakePspPage(page).pay.click();
  await page.waitForURL(orderUrl);
}

export async function declineAtPsp(page: Page, orderUrl: string): Promise<void> {
  await new FakePspPage(page).decline.click();
  await page.waitForURL(orderUrl);
}
