import { moderatoUi } from '@moderato-dev/ui-contracts/vite';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  plugins: [
    moderatoUi({ combine: ['@moderato-dev/ui-tailwind', './src/index.ts'], typesFile: false }),
  ],
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/testing/setup.ts'],
    include: ['src/**/*.test.{ts,tsx}'],
    testTimeout: 15_000,
  },
});
