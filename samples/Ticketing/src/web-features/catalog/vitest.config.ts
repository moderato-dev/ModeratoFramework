import { defineConfig } from 'vitest/config';

export default defineConfig({
  // The first test of each page file loads its lazy route cold: allow more than the default 5 s.
  test: { environment: 'jsdom', setupFiles: ['./test/setup.ts'], css: false, testTimeout: 15_000 },
});
