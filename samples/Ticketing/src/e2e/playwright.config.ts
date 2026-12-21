import { defineConfig, devices } from '@playwright/test';

export default defineConfig({
  testDir: './tests',
  // The flows share one database and its seats.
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
