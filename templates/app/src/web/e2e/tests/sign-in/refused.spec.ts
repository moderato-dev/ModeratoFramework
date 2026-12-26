import { expect, test } from '@playwright/test';
import { AccountPage } from './pages/AccountPage.js';

test.describe('Signing in', { tag: '@app' }, () => {
  test('a refused user reads why, and can start again with another account', async ({ page }) => {
    const errors: string[] = [];
    page.on('console', (message) => {
      if (/Content Security Policy/i.test(message.text())) {
        errors.push(message.text());
      }
    });
    const account = new AccountPage(page);

    await page.goto('/sign-in-refused');
    await expect(account.refused).toBeVisible();
    await account.startAgain.click();

    await expect(page).toHaveURL(/\/account$/);
    await expect(page.getByTestId('sign-in-Moderato.Bff.OpenIdConnect')).toBeVisible();
    expect(errors).toEqual([]);
  });
});
