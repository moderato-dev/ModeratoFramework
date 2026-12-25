import type { Locator, Page } from '@playwright/test';

/** The sign-in pages at `/account` and `/sign-in-refused`. */
export class AccountPage {
  readonly userName: Locator;
  readonly password: Locator;
  readonly newPassword: Locator;
  readonly repeatPassword: Locator;
  readonly refused: Locator;
  readonly startAgain: Locator;

  constructor(readonly page: Page) {
    this.userName = page.getByTestId('user-name');
    this.password = page.getByTestId('password');
    this.newPassword = page.getByTestId('new-password');
    this.repeatPassword = page.getByTestId('repeat-password');
    this.refused = page.getByTestId('sign-in-refused');
    this.startAgain = page.getByTestId('start-again');
  }
}
