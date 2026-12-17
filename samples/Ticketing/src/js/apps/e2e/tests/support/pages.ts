import type { Locator, Page } from '@playwright/test';

/** Layer 1: page objects. Low-level access to what is on the screen; no business meaning. */

/** The fake identity provider's sign-in page (tools/FakeOidc): one button per persona of personas.json. */
export class SignInPage {
  private readonly page: Page;
  constructor(page: Page) {
    this.page = page;
  }
  persona(id: string): Locator {
    return this.page.getByTestId(`sign-in-${id}`);
  }
}

export class HallsPage {
  readonly name: Locator;
  readonly zone: Locator;
  readonly rows: Locator;
  readonly seatsPerRow: Locator;
  readonly create: Locator;
  readonly halls: Locator;
  constructor(page: Page) {
    this.name = page.getByTestId('hall-name');
    this.zone = page.getByTestId('hall-zone');
    this.rows = page.getByTestId('hall-rows');
    this.seatsPerRow = page.getByTestId('hall-seats');
    this.create = page.getByTestId('create-hall');
    this.halls = page.getByRole('grid', { name: 'Halls' });
  }
}

export class PerformanceListPage {
  readonly performances: Locator;
  constructor(page: Page) {
    this.performances = page.getByRole('grid').getByRole('link');
  }
}

export class PerformanceDetailPage {
  readonly chooseSeats: Locator;
  readonly prices: Locator;
  constructor(page: Page) {
    this.chooseSeats = page.getByRole('link', { name: /choose seats/i });
    this.prices = page.getByRole('grid', { name: 'Price list' });
  }
}

export class SeatPickerPage {
  /** Free seats only: held and sold ones have "(held)" / "(sold)" in their label. */
  readonly freeSeats: Locator;
  readonly hold: Locator;
  readonly alert: Locator;
  private readonly page: Page;
  constructor(page: Page) {
    this.page = page;
    this.freeSeats = page.getByRole('checkbox', { name: /^[A-Z]+\d+$/ });
    this.hold = page.getByRole('button', { name: 'Hold seats' });
    this.alert = page.getByRole('alert');
  }
  seatByLabel(label: string): Locator {
    return this.page.getByRole('checkbox', { name: new RegExp(`^${label}\\b`) });
  }
}

export class OrderPage {
  readonly checkout: Locator;
  readonly payLink: Locator;
  readonly paid: Locator;
  readonly cancelled: Locator;
  constructor(page: Page) {
    this.checkout = page.getByRole('button', { name: 'Continue to payment' });
    this.payLink = page.getByRole('link', { name: 'Pay at the payment provider' });
    this.paid = page.getByText('Payment received');
    this.cancelled = page.getByText('Order cancelled');
  }
}

/** The stand-in payment provider's page (tools/FakePsp). */
export class FakePspPage {
  readonly pay: Locator;
  readonly decline: Locator;
  constructor(page: Page) {
    this.pay = page.getByRole('button', { name: 'Pay', exact: true });
    this.decline = page.getByRole('button', { name: 'Decline' });
  }
}

export class MyOrdersPage {
  readonly orders: Locator;
  constructor(page: Page) {
    this.orders = page.getByRole('grid').getByRole('link');
  }
}
