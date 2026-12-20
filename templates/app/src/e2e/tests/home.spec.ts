import { expect, test } from '@playwright/test';
import { arriveAtTheStartPage } from './support/flows.js';
import { HomePage } from './support/pages.js';

test.describe('The start page', { tag: '@app' }, () => {
  test('a visitor arrives at the start page of the app', async ({ page }) => {
    await arriveAtTheStartPage(page);

    await expect(new HomePage(page).heading).toBeVisible();
  });
});
