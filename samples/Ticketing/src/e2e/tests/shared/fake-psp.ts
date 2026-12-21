import type { Locator, Page } from '@playwright/test';

export class FakePspPage {
  readonly pay: Locator;
  readonly decline: Locator;

  constructor(private readonly page: Page) {
    this.pay = page.getByTestId('psp-pay');
    this.decline = page.getByTestId('psp-decline');
  }

  status(status: string): Locator {
    return this.page.getByTestId(`psp-status-${status}`);
  }
}

export async function payAtPsp(page: Page): Promise<void> {
  const psp = new FakePspPage(page);
  await psp.pay.click();
  await psp.status('paid').waitFor();
}

export async function declineAtPsp(page: Page): Promise<void> {
  const psp = new FakePspPage(page);
  await psp.decline.click();
  await psp.status('declined').waitFor();
}
