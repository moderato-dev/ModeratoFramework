import { expect, test } from '@playwright/test';
import { bob } from '../shared/personas.js';
import { signIn } from '../shared/sign-in.js';
import { openFirstPerformance } from './actions.js';

test.describe('The catalog', { tag: '@catalog' }, () => {
  test('a buyer sees the performances on sale and the price list of one', async ({ page }) => {
    await signIn(page, bob);

    const detail = await openFirstPerformance(page);

    await expect(detail.prices).toBeVisible();
    await expect(detail.chooseSeats).toBeVisible();
  });
});
