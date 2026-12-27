import type { Locator, Page } from '@playwright/test';

export class SettingsPage {
  readonly navigation: Locator;
  readonly orders: Locator;
  readonly seatsPerOrder: Locator;
  readonly back: Locator;

  constructor(page: Page) {
    this.navigation = page.getByTestId('nav-settings');
    this.orders = page.getByTestId('settings-orders');
    this.seatsPerOrder = page.getByTestId('order-settings-seats');
    this.back = page.getByTestId('settings-back');
  }
}
