import type { Page } from '@playwright/test';
import { openTheApp } from '../shared/sign-in.js';
import { HomePage } from './pages/HomePage.js';

/** Layers 2 and 3: the actions and flows of the start page, built from its page objects. */

/** A visitor arrives at the start page (signed in as the first persona when the app has sign-in). */
export async function arriveAtTheStartPage(page: Page): Promise<HomePage> {
  await openTheApp(page);
  return new HomePage(page);
}
