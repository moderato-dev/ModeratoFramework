import type { Locator, Page } from '@playwright/test';

/** The seat map of a performance (booking, SeatPickerPage): one checkbox per seat, `seat-<label>`. */
export class SeatPickerPage {
  /** Seats that can be ticked: held and sold ones are disabled. */
  readonly freeSeats: Locator;
  readonly hold: Locator;
  /** Shown when a ticked seat was taken by someone else meanwhile. */
  readonly seatsTaken: Locator;

  constructor(private readonly page: Page) {
    this.freeSeats = page.getByRole('checkbox', { disabled: false });
    this.hold = page.getByTestId('hold-seats');
    this.seatsTaken = page.getByTestId('seats-taken');
  }

  seat(label: string): Locator {
    return this.page.getByTestId(`seat-${label}`);
  }
}
