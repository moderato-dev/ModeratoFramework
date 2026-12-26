import type { Locator, Page } from '@playwright/test';

export class HallsPage {
  readonly name: Locator;
  readonly zone: Locator;
  readonly rows: Locator;
  readonly seatsPerRow: Locator;
  readonly create: Locator;
  readonly halls: Locator;

  constructor(page: Page) {
    this.name = page.getByTestId('hall-name');
    this.zone = page.getByTestId('hall-zone-0');
    this.rows = page.getByTestId('hall-rows-0');
    this.seatsPerRow = page.getByTestId('hall-seats-0');
    this.create = page.getByTestId('create-hall');
    this.halls = page.getByRole('grid');
  }

  // A hall in the list, by its name (data, not a translated text).
  hall(name: string): Locator {
    return this.halls.getByRole('rowheader', { name });
  }
}
