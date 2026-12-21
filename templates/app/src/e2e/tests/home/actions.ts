import type { Page } from '@playwright/test';
import { openTheApp } from '../shared/sign-in.js';
import { HomePage } from './pages/HomePage.js';

export async function arriveAtTheStartPage(page: Page): Promise<HomePage> {
  await openTheApp(page);
  return new HomePage(page);
}
