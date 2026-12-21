//#if (signIn)
import type { Locator, Page } from '@playwright/test';
import { firstPersona, type Persona } from './personas.js';

export class SignInPage {
  constructor(private readonly page: Page) {}

  persona(id: string): Locator {
    return this.page.getByTestId(`sign-in-${id}`);
  }
}

export async function signIn(page: Page, persona: Persona, path = '/'): Promise<void> {
  await page.goto(path);
  await new SignInPage(page).persona(persona.id).click();
  await page.waitForURL((url) => url.pathname.startsWith(path));
}

export async function openTheApp(page: Page, path = '/'): Promise<void> {
  await signIn(page, firstPersona, path);
}
//#else
import type { Page } from '@playwright/test';

export async function openTheApp(page: Page, path = '/'): Promise<void> {
  await page.goto(path);
}
//#endif
