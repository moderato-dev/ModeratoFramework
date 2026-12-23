import { moderatoUi } from '@moderato-dev/ui-contracts/vite';
import react from '@vitejs/plugin-react';
import { msw } from 'msw/vite';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  plugins: [
    react(),
    moderatoUi({ combine: ['@moderato-dev/ui-tailwind'] }), // the components behind the UI contracts (ADR-0040)
    msw(),
  ],
  build: {
    sourcemap: true,
    target: 'es2023',
  },
  test: { environment: 'jsdom', setupFiles: ['./test/setup.ts'], css: false },
});
