import { expect, test } from '@playwright/test';
import { alice } from '../shared/personas.js';
import { signIn } from '../shared/sign-in.js';
import { createHall } from './actions.js';

test.describe('The back office', { tag: '@backoffice' }, () => {
  test('an organiser creates a hall and sees it listed', async ({ page }) => {
    const name = `Studio ${String(Date.now())}`;
    await signIn(page, alice, '/backoffice/halls');

    const halls = await createHall(page, { name, zone: 'Floor', rows: 2, seatsPerRow: 5 });

    await expect(halls.hall(name)).toBeVisible();
  });
});
