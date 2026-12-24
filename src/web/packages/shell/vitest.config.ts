import { moderatoUi } from '@moderato-dev/ui-contracts/vite';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  plugins: [moderatoUi({ combine: ['./test/ui.tsx'], typesFile: false })],
  test: { environment: 'jsdom', setupFiles: ['./test/setup.ts'], testTimeout: 15_000 },
});
