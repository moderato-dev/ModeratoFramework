import { moderatoUi } from '@moderato-dev/ui-contracts/vite';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  plugins: [
    moderatoUi({
      combine: ['@moderato-dev/ui-tailwind', '@moderato-dev/ui-markdown'],
      typesFile: false,
    }),
  ],
  // The first test of each page file loads its lazy route cold: allow more than the default 5 s.
  test: { environment: 'jsdom', setupFiles: ['./test/setup.ts'], css: false, testTimeout: 15_000 },
});
