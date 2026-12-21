import type { Locator, Page } from '@playwright/test';

export class OrderPage {
  readonly checkout: Locator;
  readonly payLink: Locator;

  constructor(private readonly page: Page) {
    this.checkout = page.getByTestId('checkout');
    this.payLink = page.getByTestId('pay-link');
  }

  // The state badge, by the order's state (`Paid`, `Cancelled`): not its translated text.
  status(state: string): Locator {
    return this.page.getByTestId(`order-status-${state}`);
  }
}
