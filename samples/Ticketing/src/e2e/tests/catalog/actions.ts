import type { Page } from '@playwright/test';
import { PerformanceDetailPage } from './pages/PerformanceDetailPage.js';
import { PerformanceListPage } from './pages/PerformanceListPage.js';

/** Layers 2 and 3: the actions and flows of the catalog. */

/** From the public list to the first performance on sale. */
export async function openFirstPerformance(page: Page): Promise<PerformanceDetailPage> {
  await new PerformanceListPage(page).performances.first().click();
  return new PerformanceDetailPage(page);
}
