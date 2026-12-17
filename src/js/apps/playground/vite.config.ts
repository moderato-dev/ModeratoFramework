import react from '@vitejs/plugin-react';
import { msw } from 'msw/vite';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  plugins: [react(), msw()],
  build: { sourcemap: true, target: 'es2023' },
  test: { environment: 'jsdom', setupFiles: ['./test/setup.ts'], css: false },
});
