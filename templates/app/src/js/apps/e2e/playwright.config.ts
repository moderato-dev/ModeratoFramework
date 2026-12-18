import { defineConfig, devices } from '@playwright/test';

/**
 * End-to-end flows against the real running app: the host (https://localhost:7180, serves apps/web/dist) and, with sign-in, the fake
 * identity provider (:5290). `node scripts/e2e/run.mjs` starts them. One worker: the flows share one database.
 */
export default defineConfig({
  testDir: './tests',
  workers: 1,
  fullyParallel: false,
  timeout: 90_000,
  expect: { timeout: 15_000 },
  reporter: [['list']],
  use: {
    baseURL: process.env['APP_URL'] ?? 'https://localhost:7180',
    ignoreHTTPSErrors: true, // the development certificate
    testIdAttribute: 'data-testid',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
});
