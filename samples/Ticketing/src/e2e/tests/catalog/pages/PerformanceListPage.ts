import type { Locator, Page } from '@playwright/test';

export class PerformanceListPage {
  readonly performances: Locator;

  constructor(page: Page) {
    this.performances = page.getByRole('grid').getByRole('link');
  }
}
