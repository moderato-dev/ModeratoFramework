import { expect, test } from '@playwright/test';
import { alice, createHall, signIn } from './support/actions.js';
import { HallsPage } from './support/pages.js';

test.describe('The back office', { tag: '@backoffice' }, () => {
  test('an organiser creates a hall and sees it listed', async ({ page }) => {
    const name = `Studio ${String(Date.now())}`;
    await signIn(page, alice, '/backoffice/halls');

    await createHall(page, { name, zone: 'Floor', rows: 2, seatsPerRow: 5 });

    await expect(new HallsPage(page).halls.getByText(name)).toBeVisible();
  });
});
