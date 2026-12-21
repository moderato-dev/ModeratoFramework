import type { Locator, Page } from '@playwright/test';

/** The halls of the back office (backoffice, HallsPage): the list and the form that adds one. */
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
    this.halls = page.getByRole('grid');
  }

  /** A hall in the list, by its name (data, not a translated text). */
  hall(name: string): Locator {
    return this.halls.getByRole('rowheader', { name });
  }
}
