import type { Page } from '@playwright/test';
import { PerformanceDetailPage } from './pages/PerformanceDetailPage.js';
import { PerformanceListPage } from './pages/PerformanceListPage.js';

export async function openFirstPerformance(page: Page): Promise<PerformanceDetailPage> {
  await new PerformanceListPage(page).performances.first().click();
  return new PerformanceDetailPage(page);
}
