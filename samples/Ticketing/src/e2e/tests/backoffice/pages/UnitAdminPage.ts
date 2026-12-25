import type { Locator, Page } from '@playwright/test';

export class UnitAdminPage {
  readonly users: Locator;
  readonly roles: Locator;
  readonly venue: Locator;
  readonly venueOpen: Locator;
  readonly venueName: Locator;
  readonly venueSave: Locator;
  readonly venueRefused: Locator;
  readonly empty: Locator;
  readonly admin: Locator;

  constructor(page: Page) {
    this.admin = page.getByTestId('admin');
    this.users = page.getByTestId('admin-users');
    this.roles = page.getByTestId('admin-roles');
    this.venue = page.getByTestId('admin-venue');
    this.venueOpen = page.getByTestId('admin-venue-open');
    this.venueName = page.getByTestId('venue-name');
    this.venueSave = page.getByTestId('venue-save');
    this.venueRefused = page.getByTestId('venue-refused');
    this.empty = page.getByTestId('admin-empty');
  }
}
