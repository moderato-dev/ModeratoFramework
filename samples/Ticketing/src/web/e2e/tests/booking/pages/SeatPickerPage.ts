import type { Locator, Page } from '@playwright/test';

export class SeatPickerPage {
  readonly freeSeats: Locator;
  readonly hold: Locator;
  readonly seatsTaken: Locator;

  constructor(private readonly page: Page) {
    this.freeSeats = page.getByTestId(/^seat-/).and(page.locator(':enabled'));
    this.hold = page.getByTestId('hold-seats');
    this.seatsTaken = page.getByTestId('seats-taken');
  }

  seat(label: string): Locator {
    return this.page.getByTestId(`seat-${label}`);
  }
}
