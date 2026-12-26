import type { Locator, Page } from '@playwright/test';

export class InvitationsPage {
  readonly invite: Locator;
  readonly email: Locator;

  constructor(private readonly page: Page) {
    this.invite = page.getByTestId('invite');
    this.email = page.getByTestId('invite-email');
  }

  role(role: string): Locator {
    return this.page.getByTestId(`invite-role-${role}`);
  }

  // The label, as a user clicks it: it moves when a message appears above it.
  roleLabel(role: string): Locator {
    return this.page.locator(`[data-testid="invite-role-${role}"] + div label`);
  }
}
