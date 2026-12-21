import type { Locator, Page } from '@playwright/test';

export class MyOrdersPage {
  readonly orders: Locator;

  constructor(page: Page) {
    this.orders = page.getByRole('grid').getByRole('link');
  }
}
