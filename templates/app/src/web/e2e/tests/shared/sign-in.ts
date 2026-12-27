//#if (signIn)
import type { Locator, Page } from '@playwright/test';
import { firstPersona, type Persona } from './personas.js';

export class SignInPage {
  constructor(private readonly page: Page) {}

  //#if (bff && (authWindows || authLocal))
  /** More than one way to sign in: the app asks which. */
  get fakeProvider(): Locator {
    return this.page.getByTestId('sign-in-Moderato.Bff.OpenIdConnect');
  }

  //#endif
  persona(id: string): Locator {
    return this.page.getByTestId(`sign-in-${id}`);
  }
}

export async function signIn(page: Page, persona: Persona, path = '/'): Promise<void> {
  await page.goto(path);
  const signInPage = new SignInPage(page);
  //#if (bff && (authWindows || authLocal))
  await signInPage.fakeProvider.click();
  //#endif
  await signInPage.persona(persona.id).click();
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
