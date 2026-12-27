import { expect, test } from '@playwright/test';
import { bob } from '../shared/personas.js';
import { signIn } from '../shared/sign-in.js';
import {
  comeBackToTheTab,
  openTheStartPage,
  removeTheCatalogPage,
  useAnOlderFrontend,
} from './actions.js';

const unknownPerformance = '/catalog/01900000-0000-7000-8000-000000000000';

test.describe('A tab that stays open over a deploy', { tag: '@version' }, () => {
  // A call that is still on its way when the test ends would fail the test in its route.
  test.afterEach(({ page }) => page.unrouteAll({ behavior: 'ignoreErrors' }));

  test('hears of the new version when the user comes back to it, without using the session', async ({
    page,
  }) => {
    await useAnOlderFrontend(page);
    await openTheStartPage(page);
    await expect(page.getByTestId('new-version')).toHaveCount(0);

    const check = page.waitForRequest('**/health/live');
    await comeBackToTheTab(page);

    expect(await (await check).allHeaders()).not.toHaveProperty('cookie');
    await expect(page.getByTestId('new-version')).toBeVisible();
  });

  test('offers the new version for a page whose file is gone, and refreshes only when asked', async ({
    page,
  }) => {
    await useAnOlderFrontend(page);
    await openTheStartPage(page);
    const putBack = await removeTheCatalogPage(page);
    let loads = 0;
    page.on('load', () => loads++);

    await page.getByTestId('nav-catalog').click();

    await expect(page.getByTestId('problem')).toContainText('A new version is available');
    expect(loads).toBe(0);

    await putBack();
    await page.getByTestId('problem-refresh').click();
    await expect(page.getByTestId('problem')).toHaveCount(0);
    await expect(page).toHaveURL(/\/catalog$/);
    await expect.poll(() => loads).toBe(1);
    await page.waitForLoadState('networkidle'); // a second reload would have started by now
    expect(loads).toBe(1);
  });

  test('says the page is out of date when a call fails', async ({ page }) => {
    await useAnOlderFrontend(page);
    await signIn(page, bob);

    await page.goto(unknownPerformance);

    await expect(page.getByTestId('problem')).toContainText('This page is out of date');
  });

  test('shows the normal not-found page, and no new version, while both run the same version', async ({
    page,
  }) => {
    await signIn(page, bob);

    await page.goto(unknownPerformance);

    await expect(page.getByTestId('page-not-found')).toBeVisible();
    await expect(page.getByTestId('new-version')).toHaveCount(0);
  });
});
