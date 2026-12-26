import { expect, test, type Page } from '@playwright/test';
import { AccountPage } from './pages/AccountPage.js';

// The Migrator added this account (scripts/e2e/run.mjs has its one-time password).
const email = process.env['Moderato__Identity__FirstAdmin__Email'] ?? '';
const oneTimePassword = process.env['Moderato__Identity__FirstAdmin__Password'] ?? '';

const sessionStatus = async (page: Page) =>
  (await page.request.get('/bff/user', { headers: { 'X-CSRF': '1' } })).status();

test.describe('The first admin', { tag: '@app' }, () => {
  test('chooses an own password before the first session starts', async ({ page }) => {
    const account = new AccountPage(page);
    const ownPassword = `Own-${oneTimePassword}`;

    await page.goto('/');
    await account.userName.fill(email);
    await account.userName.press('Enter');
    await account.password.fill(oneTimePassword);
    await account.password.press('Enter');
    await account.newPassword.fill(ownPassword);
    expect(await sessionStatus(page)).toBe(401);
    await account.repeatPassword.fill(ownPassword);
    await account.repeatPassword.press('Enter');

    await expect(page).not.toHaveURL(/\/account/);
    expect(await sessionStatus(page)).toBe(200);
  });
});
