import { expect, test } from '@playwright/test';
import { declineAtPsp, payAtPsp } from '../shared/fake-psp.js';
import { bob, carol } from '../shared/personas.js';
import { newPerson, signIn } from '../shared/sign-in.js';
import {
  bookAndGoToPsp,
  openSeatPickerOfFirstPerformance,
  pickFirstFreeSeat,
  pickSeat,
} from './actions.js';
import { MyOrdersPage } from './pages/MyOrdersPage.js';
import { OrderPage } from './pages/OrderPage.js';
import { SeatPickerPage } from './pages/SeatPickerPage.js';

test.describe('Booking tickets', { tag: '@booking' }, () => {
  test('a buyer books a seat and pays', async ({ page }) => {
    const reservation = await bookAndGoToPsp(page, bob);
    await payAtPsp(page);

    // Back to the order: the PSP's webhook turns it into a paid order.
    await page.goto(reservation.orderUrl);
    await expect(new OrderPage(page).status('Paid')).toBeVisible({ timeout: 30_000 });

    // The order is in "my orders" and the seat is sold.
    await page.goto('/booking/orders');
    await expect(new MyOrdersPage(page).orders.first()).toBeVisible();
    await page.goto(reservation.seatPickerUrl);
    await expect(new SeatPickerPage(page).seat(reservation.seat)).toBeDisabled();
  });

  test('a declined payment frees the seats', async ({ page }) => {
    const reservation = await bookAndGoToPsp(page, bob);
    await declineAtPsp(page);

    await page.goto(reservation.orderUrl);
    await expect(new OrderPage(page).status('Cancelled')).toBeVisible({ timeout: 30_000 });

    await page.goto(reservation.seatPickerUrl);
    await expect(new SeatPickerPage(page).seat(reservation.seat)).toBeEnabled();
  });

  test('two buyers holding the same seat: one succeeds, the other sees the conflict', async ({
    browser,
  }) => {
    const first = await newPerson(browser);
    const second = await newPerson(browser);
    try {
      await signIn(first.page, bob);
      await signIn(second.page, carol);
      await openSeatPickerOfFirstPerformance(first.page);
      await openSeatPickerOfFirstPerformance(second.page);

      // Both see the same free seat and tick it.
      const seat = await pickFirstFreeSeat(first.page);
      await pickSeat(second.page, seat);

      // The first holds it.
      await new SeatPickerPage(first.page).hold.click();
      await first.page.waitForURL(/\/booking\/orders\/[0-9a-f-]+$/);

      // The second still sees it free (stale map), tries, and is told what happened.
      const picker = new SeatPickerPage(second.page);
      await picker.hold.click();
      await expect(picker.seatsTaken).toBeVisible();
      await expect(picker.seat(seat)).toBeDisabled();
      await expect(second.page).toHaveURL(/\/booking\/performances\//);
    } finally {
      await first.context.close();
      await second.context.close();
    }
  });

  test('two pages that failed both load again when the buyer comes back', async ({ page }) => {
    await signIn(page, bob);
    const failing = /\/api\/(reservations\/orders|catalog\/performances)/;
    await page.route(failing, (route) => route.fulfill({ status: 500, json: { status: 500 } }));
    const problem = page.getByTestId('problem');
    const open = (path: string) => page.locator(`nav a[href="${path}"]`).click();
    await open('/booking/orders');
    await expect(problem).toBeVisible({ timeout: 15_000 });
    await open('/catalog');
    await expect(page).toHaveURL(/\/catalog/);
    await expect(problem).toBeVisible({ timeout: 15_000 });

    await page.unroute(failing);
    await open('/booking/orders');
    await expect(page.getByRole('grid')).toBeVisible();
    await open('/catalog');
    await expect(page.getByRole('grid')).toBeVisible();
    await expect(problem).toBeHidden();
  });
});
