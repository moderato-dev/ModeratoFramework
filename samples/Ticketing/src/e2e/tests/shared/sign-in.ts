import type { Browser, BrowserContext, Locator, Page } from '@playwright/test';
import type { Persona } from './personas.js';

export class SignInPage {
  constructor(private readonly page: Page) {}

  persona(id: string): Locator {
    return this.page.getByTestId(`sign-in-${id}`);
  }
}

export async function signIn(page: Page, persona: Persona, path = '/catalog'): Promise<void> {
  await page.goto(path);
  await new SignInPage(page).persona(persona.id).click();
  await page.waitForURL((url) => url.pathname.startsWith(path));
}

// A fresh browser context (own cookies): one person, one session.
export async function newPerson(
  browser: Browser,
): Promise<{ context: BrowserContext; page: Page }> {
  // A context made by hand does not get the config's baseURL.
  const context = await browser.newContext({
    baseURL: process.env['APP_URL'] ?? 'https://localhost:7180',
    ignoreHTTPSErrors: true,
  });
  return { context, page: await context.newPage() };
}
