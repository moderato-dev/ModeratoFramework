import { moderatoUi } from '@moderato-dev/ui-contracts/vite';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  plugins: [moderatoUi({ combine: ['@moderato-dev/ui-tailwind'], typesFile: false })],
  test: { environment: 'jsdom', setupFiles: ['./test/setup.ts'], css: false, testTimeout: 15_000 },
});
