import type { Locator, Page } from '@playwright/test';

export class DiscountCodesPage {
  readonly code: Locator;
  readonly percentage: Locator;
  readonly create: Locator;

  constructor(page: Page) {
    this.code = page.getByTestId('code-code');
    this.percentage = page.getByTestId('code-percentage');
    this.create = page.getByTestId('create-code');
  }
}
