import { expect, test } from '@playwright/test';
import { arriveAtTheStartPage } from './actions.js';

test.describe('The start page', { tag: '@app' }, () => {
  test('a visitor arrives at the start page of the app', async ({ page }) => {
    const home = await arriveAtTheStartPage(page);

    await expect(home.heading).toBeVisible();
  });
});
