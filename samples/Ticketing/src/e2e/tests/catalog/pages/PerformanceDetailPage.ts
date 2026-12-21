import type { Locator, Page } from '@playwright/test';

export class PerformanceDetailPage {
  readonly chooseSeats: Locator;
  readonly prices: Locator;

  constructor(page: Page) {
    this.chooseSeats = page.getByTestId('choose-seats');
    this.prices = page.getByRole('grid');
  }
}
