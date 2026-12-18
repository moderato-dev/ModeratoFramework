import type { Page } from '@playwright/test';
//#if (signIn)
import { firstPersona, signIn } from './actions.js';
//#else
import { openTheApp } from './actions.js';
//#endif

/** Layer 3: business flows, built from actions. A new feature adds its flows here and its spec in tests/. */

/** A visitor arrives at the start page (signed in as the first persona when the app has sign-in). */
export async function arriveAtTheStartPage(page: Page): Promise<void> {
//#if (signIn)
  await signIn(page, firstPersona);
//#else
  await openTheApp(page);
//#endif
}
