import type { Locator, Page } from '@playwright/test';

/** Layer 1: page objects. Low-level access to what is on the screen; no business meaning. */

//#if (signIn)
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

//#endif
/** The start page of the app (apps/web, home.tsx). */
export class HomePage {
  readonly heading: Locator;
  constructor(page: Page) {
    this.heading = page.getByRole('heading', { level: 1 });
  }
}
