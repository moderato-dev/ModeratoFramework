import { expect, type Page } from '@playwright/test';
import { bob } from '../shared/personas.js';
import { signIn } from '../shared/sign-in.js';

/** The version scripts/e2e/run.mjs gives the frontend build and the host. */
const deployedVersion = '2026.2.0';
const olderVersion = '2026.1.0';

/** A tab from before a deploy: the frontend of an older version, on the real host of the deployed one. */
export async function useAnOlderFrontend(page: Page): Promise<void> {
  await page.route('**/assets/*.js', async (route) => {
    const response = await route.fetch();
    const script = (await response.text()).replaceAll(deployedVersion, olderVersion);
    await route.fulfill({ response, body: script });
  });
}

/** Opened before the deploy: the API answers with the older version, so the app knows no newer one yet. */
export async function openTheStartPage(page: Page): Promise<void> {
  await page.route('**/api/**', async (route) => {
    const response = await route.fetch();
    const headers = { ...response.headers(), 'moderato-app-version': olderVersion };
    await route.fulfill({ response, headers });
  });
  await signIn(page, bob, '/');
  await expect(page.getByTestId('navigation')).toBeVisible();
}

export async function comeBackToTheTab(page: Page): Promise<void> {
  await page.evaluate(() => document.dispatchEvent(new Event('visibilitychange')));
}

/** The files of the page are gone after the deploy; returns how to put them back. */
export async function removeTheCatalogPage(page: Page): Promise<() => Promise<void>> {
  const files = '**/assets/CatalogListPage-*.js';
  await page.route(files, (route) => route.fulfill({ status: 404 }));
  return () => page.unroute(files);
}
