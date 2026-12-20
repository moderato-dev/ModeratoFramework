import { expect, test } from '@playwright/test';
import { bob, signIn } from './support/actions.js';
import { PerformanceDetailPage, PerformanceListPage } from './support/pages.js';

test.describe('The catalog', { tag: '@catalog' }, () => {
  test('a buyer sees the performances on sale and the price list of one', async ({ page }) => {
    await signIn(page, bob);

    await new PerformanceListPage(page).performances.first().click();

    const detail = new PerformanceDetailPage(page);
    await expect(detail.prices).toBeVisible();
    await expect(detail.chooseSeats).toBeVisible();
  });
});
