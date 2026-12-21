import type { Locator, Page } from '@playwright/test';

/** The public list of performances on sale (catalog, CatalogListPage). */
export class PerformanceListPage {
  readonly performances: Locator;

  constructor(page: Page) {
    this.performances = page.getByRole('grid').getByRole('link');
  }
}
