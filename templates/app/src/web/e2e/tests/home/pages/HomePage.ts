import type { Locator, Page } from '@playwright/test';

/** Layer 1: the start page of the app (src/web/app, home.tsx). */
export class HomePage {
  readonly heading: Locator;

  constructor(page: Page) {
    this.heading = page.getByRole('heading', { level: 1 });
  }
}
