import { expect, test } from '@playwright/test';
import { carol, bob, declineAtPsp, newPerson, openSeatPickerOfFirstPerformance, payAtPsp, pickFirstFreeSeat, pickSeat, signIn } from './support/actions.js';
import { bookAndGoToPsp } from './support/flows.js';
import { MyOrdersPage, OrderPage, SeatPickerPage } from './support/pages.js';

test.describe('Booking tickets', { tag: '@booking' }, () => {
  test('a buyer books a seat and pays', async ({ page }) => {
    const reservation = await bookAndGoToPsp(page, bob);
    await payAtPsp(page);

    // Back to the order: the PSP's webhook turns it into a paid order.
    await page.goto(reservation.orderUrl);
    await expect(new OrderPage(page).paid).toBeVisible({ timeout: 30_000 });

    // The order is in "my orders" and the seat is sold.
    await page.goto('/booking/orders');
    await expect(new MyOrdersPage(page).orders.first()).toBeVisible();
    await page.goto(reservation.seatPickerUrl);
    await expect(new SeatPickerPage(page).seatByLabel(reservation.seat)).toHaveAccessibleName(`${reservation.seat} (sold)`);
    await expect(new SeatPickerPage(page).seatByLabel(reservation.seat)).toBeDisabled();
  });

  test('a declined payment frees the seats', async ({ page }) => {
    const reservation = await bookAndGoToPsp(page, bob);
    await declineAtPsp(page);

    await page.goto(reservation.orderUrl);
    await expect(new OrderPage(page).cancelled).toBeVisible({ timeout: 30_000 });

    await page.goto(reservation.seatPickerUrl);
    const seat = new SeatPickerPage(page).seatByLabel(reservation.seat);
    await expect(seat).toHaveAccessibleName(reservation.seat);
    await expect(seat).toBeEnabled();
  });

  test('two buyers holding the same seat: one succeeds, the other sees the conflict', async ({ browser }) => {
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
      await expect(picker.alert).toContainText(/taken by someone else/i);
      await expect(picker.seatByLabel(seat)).toHaveAccessibleName(`${seat} (held)`);
      await expect(picker.seatByLabel(seat)).toBeDisabled();
      await expect(second.page).toHaveURL(/\/booking\/performances\//);
    } finally {
      await first.context.close();
      await second.context.close();
    }
  });
});
