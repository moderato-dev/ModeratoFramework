import { expect, test, type Page } from '@playwright/test';
import { openTheApp } from '../shared/sign-in.js';

const internetExplorer = 'Mozilla/5.0 (Windows NT 10.0; WOW64; Trident/7.0; rv:11.0) like Gecko';

/** CSP violations the browser reports in the console (an inline script would be one). */
function cspViolations(page: Page): string[] {
  const violations: string[] = [];
  page.on('console', (message) => {
    if (/Content Security Policy/i.test(message.text())) {
      violations.push(message.text());
    }
  });
  return violations;
}

test.describe('Browser support', { tag: '@browser' }, () => {
  test('a supported browser opens the app without a CSP violation', async ({ page }) => {
    const violations = cspViolations(page);

    // With sign-in, `/` goes to the identity provider first: openTheApp signs in.
    await openTheApp(page);

    await expect(page).not.toHaveURL(/unsupported/);
    await expect(page.locator('#root')).not.toBeEmpty();
    expect(violations).toEqual([]);
  });

  test.describe('an unsupported browser', () => {
    test.use({ userAgent: internetExplorer });

    test('goes to the page that lists the supported browsers, without a CSP violation', async ({
      page,
    }) => {
      const violations = cspViolations(page);

      await page.goto('/');

      await expect(page).toHaveURL(/\/unsupported\.html$/);
      await expect(
        page.getByRole('heading', { name: 'This browser is not supported' }),
      ).toBeVisible();
      await expect(page.getByRole('listitem').first()).toBeVisible();
      expect(violations).toEqual([]);
    });
  });
});
