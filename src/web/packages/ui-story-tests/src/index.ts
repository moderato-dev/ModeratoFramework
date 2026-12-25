import { join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { storybookTest } from '@storybook/addon-vitest/vitest-plugin';
import { playwright } from '@vitest/browser-playwright';
import type { ViteUserConfig } from 'vitest/config';

/**
 * Vitest config of a UI package: each story of its `.storybook` is a test, once light and once dark.
 * Screenshots are compared or made only in the browser container that `scripts/story-tests.mjs` starts.
 */
export async function storyTests(packageDir: string): Promise<ViteUserConfig> {
  const { STORY_BROWSER: wsEndpoint, STORY_SCREENSHOTS: mode } = process.env;
  const container = wsEndpoint && { connectOptions: { wsEndpoint, exposeNetwork: '<loopback>' } };
  const browser = (colorScheme: 'light' | 'dark') => ({
    browser: 'chromium' as const,
    name: colorScheme,
    provider: playwright({
      ...container,
      contextOptions: { colorScheme, locale: 'en-US', timezoneId: 'UTC' },
    }),
  });
  return {
    plugins: await storybookTest({ configDir: join(packageDir, '.storybook') }),
    optimizeDeps: {
      // Known before the first story: a package found later reloads the page and fails the story.
      entries: [join(packageDir, 'src/index.ts')],
      // React Aria draws every virtualized row under NODE_ENV `test`, unless this is set.
      rolldownOptions: { transform: { define: { 'process.env.VIRT_ON': '"true"' } } },
    },
    test: {
      name: 'stories',
      // The Storybook plugin turns writing off; the server writes the screenshots.
      api: { allowWrite: Boolean(container) },
      setupFiles: [fileURLToPath(new URL('./setup.js', import.meta.url))],
      provide: { screenshots: Boolean(container) },
      update: mode === 'update' ? 'all' : 'none',
      browser: {
        enabled: true,
        headless: true,
        screenshotFailures: false,
        instances: [browser('light'), browser('dark')],
        expect: {
          toMatchScreenshot: {
            // The default (0.1) lets a slightly different token colour pass; below 0.025 a rounded corner may differ per run.
            comparatorOptions: { threshold: 0.03 },
            resolveScreenshotPath: ({ arg, ext }) =>
              resolve(packageDir, 'screenshots', `${arg}${ext}`),
            resolveDiffPath: ({ arg, ext }) =>
              resolve(packageDir, 'test-results/stories', `${arg}${ext}`),
          },
        },
      },
    },
  };
}
