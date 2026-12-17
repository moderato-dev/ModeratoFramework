import { defineConfig, devices } from '@playwright/test';

/**
 * End-to-end flows against the real running app: host (https://localhost:7180, serves apps/web/dist), FakeOidc (:5290)
 * and FakePsp (:5280). One worker: the flows share one database and the seats in it.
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
