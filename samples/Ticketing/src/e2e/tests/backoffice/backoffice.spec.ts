import { expect, test } from '@playwright/test';
import { alice } from '../shared/personas.js';
import { signIn } from '../shared/sign-in.js';
import { createHall } from './actions.js';
import { DiscountCodesPage } from './pages/DiscountCodesPage.js';
import { HallsPage } from './pages/HallsPage.js';

test.describe('The back office', { tag: '@backoffice' }, () => {
  test('an organiser creates a hall and sees it listed', async ({ page }) => {
    const name = `Studio ${String(Date.now())}`;
    await signIn(page, alice, '/backoffice/halls');

    const halls = await createHall(page, { name, zone: 'Floor', rows: 2, seatsPerRow: 5 });

    await expect(halls.hall(name)).toBeVisible();
  });

  test('one click submits the form from a field with an invalid value', async ({ page }) => {
    await signIn(page, alice, '/backoffice/discount-codes');
    const codes = new DiscountCodesPage(page);
    await codes.code.fill('BAD CODE!');

    await codes.create.click();

    await expect(codes.percentage).toHaveAttribute('aria-invalid', 'true');
  });

  test('one click submits the form when leaving the last field clears its error', async ({
    page,
  }) => {
    const name = `Corrected ${String(Date.now())}`;
    await signIn(page, alice, '/backoffice/halls');
    const halls = new HallsPage(page);
    await halls.create.click();
    await expect(halls.seatsPerRow).toHaveAttribute('aria-invalid', 'true');

    await createHall(page, { name, zone: 'Floor', rows: 2, seatsPerRow: 5 });

    await expect(halls.hall(name)).toBeVisible();
  });

  test('more seats per row than allowed is refused and stays in the field', async ({ page }) => {
    const name = `Too wide ${String(Date.now())}`;
    await signIn(page, alice, '/backoffice/halls');

    const halls = await createHall(page, { name, zone: 'Floor', rows: 1, seatsPerRow: 9999 });

    await expect(halls.seatsPerRow).toHaveAttribute('aria-invalid', 'true');
    await expect(halls.seatsPerRow).toHaveValue('9,999');

    await halls.seatsPerRow.press('Enter');

    await expect(halls.seatsPerRow).toHaveValue('9,999');
    await expect(halls.hall(name)).toBeHidden();
  });

  test('Enter in the last field saves a correctly filled form', async ({ page }) => {
    const name = `Entered ${String(Date.now())}`;
    await signIn(page, alice, '/backoffice/halls');
    const halls = new HallsPage(page);
    await halls.name.fill(name);
    await halls.zone.fill('Floor');
    await halls.rows.fill('4');
    await halls.seatsPerRow.fill('8');

    await halls.seatsPerRow.press('Enter');

    await expect(halls.hall(name)).toBeVisible();
    await expect(halls.seatsPerRow).toBeFocused();
  });
});
