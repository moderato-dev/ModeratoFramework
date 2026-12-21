//#if (signIn)
import type { Locator, Page } from '@playwright/test';
import { firstPersona, type Persona } from './personas.js';

/** The fake identity provider's sign-in page (tools/FakeOidc): one button per persona of personas.json. */
export class SignInPage {
  constructor(private readonly page: Page) {}

  persona(id: string): Locator {
    return this.page.getByTestId(`sign-in-${id}`);
  }
}

/** Opens the app; the app sends an anonymous visitor through the BFF to the identity provider (the real OIDC code flow). */
export async function signIn(page: Page, persona: Persona, path = '/'): Promise<void> {
  await page.goto(path);
  await new SignInPage(page).persona(persona.id).click();
  await page.waitForURL((url) => url.pathname.startsWith(path));
}

/** Opens the app at `path`, signed in as the first persona. A feature's flows start here (`pnpm gen:feature`). */
export async function openTheApp(page: Page, path = '/'): Promise<void> {
  await signIn(page, firstPersona, path);
}
//#else
import type { Page } from '@playwright/test';

/** Opens the app at `path` (no sign-in, --auth none). A feature's flows start here (`pnpm gen:feature`). */
export async function openTheApp(page: Page, path = '/'): Promise<void> {
  await page.goto(path);
}
//#endif
