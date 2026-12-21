import type { Locator, Page } from '@playwright/test';

/** One performance with its price list (catalog, CatalogDetailPage). */
export class PerformanceDetailPage {
  readonly chooseSeats: Locator;
  readonly prices: Locator;

  constructor(page: Page) {
    this.chooseSeats = page.getByTestId('choose-seats');
    this.prices = page.getByRole('grid');
  }
}
