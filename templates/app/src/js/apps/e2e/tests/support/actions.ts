//#if (signIn)
import { readFileSync } from 'node:fs';
//#endif
import type { Page } from '@playwright/test';
//#if (signIn)
import { SignInPage } from './pages.js';
//#endif

/** Layer 2: functional actions with a business meaning, built from page objects. */

//#if (signIn)
/** A persona of personas.json: the fake identity provider signs them in without a password. */
export interface Persona {
  id: string;
}

/** The first persona of personas.json: never a name in a test, the `tenants` template parameter decides it. */
export const firstPersona: Persona = (JSON.parse(readFileSync(new URL('../../../../../../personas.json', import.meta.url), 'utf8')) as Persona[])[0]!;

/** Opens the app; the app sends an anonymous visitor through the BFF to the identity provider (the real OIDC code flow). */
export async function signIn(page: Page, persona: Persona, path = '/'): Promise<void> {
  await page.goto(path);
  await new SignInPage(page).persona(persona.id).click();
  await page.waitForURL((url) => url.pathname.startsWith(path));
}
//#else
/** Opens the app (no sign-in, --auth none). */
export async function openTheApp(page: Page, path = '/'): Promise<void> {
  await page.goto(path);
}
//#endif
