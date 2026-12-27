import { expect, test } from '@playwright/test';
import { alice } from '../shared/personas.js';
import { signIn } from '../shared/sign-in.js';
import { SettingsPage } from './pages/SettingsPage.js';

test.describe('The settings of an organisation', { tag: '@backoffice' }, () => {
  test('an admin opens a section from the list', async ({ page }) => {
    await signIn(page, alice, '/backoffice/halls');
    const settings = new SettingsPage(page);

    await settings.navigation.click();
    await settings.orders.click();

    await expect(settings.seatsPerOrder).toBeVisible();
    await expect(settings.orders).toBeVisible();
  });

  test('a phone shows the list, then the section with a way back', async ({ page }) => {
    await page.setViewportSize({ width: 375, height: 700 });
    await signIn(page, alice, '/settings/orders');
    const settings = new SettingsPage(page);
    await expect(settings.seatsPerOrder).toBeVisible();
    await expect(settings.orders).toBeHidden();

    await settings.back.click();

    await expect(settings.orders).toBeVisible();
    await expect(settings.seatsPerOrder).toBeHidden();
  });
});
