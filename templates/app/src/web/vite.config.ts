import { moderatoI18n } from '@moderato-dev/i18n/vite';
import { browserslistToEsbuild, moderatoBrowserSupport } from '@moderato-dev/shell/vite';
import { moderatoUi } from '@moderato-dev/ui-contracts/vite';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

/** The .NET host (launchSettings.json): sign-in (/bff) and the API (/api, every module is mounted under it) are proxied to it in development. */
const proxy = {
  target: 'https://localhost:7180',
  secure: false, // the development certificate
  changeOrigin: true, // the host builds the OIDC redirect uri from the Host header: it must be the registered https://localhost:7180
};

export default defineConfig({
  plugins: [
    react(),
    moderatoUi({ combine: ['@moderato-dev/ui-tailwind'] }), // the components behind the UI contracts (ADR-0040)
    moderatoI18n({ namespace: 'app' }), // typed message keys from the base language of languages.json; <noscript> per language
    moderatoBrowserSupport(), // blocks a browser outside package.json "browserslist" (ADR-0052)
  ],
  build: {
    sourcemap: true,
    target: browserslistToEsbuild(), // the same browserslist
    chunkSizeWarningLimit: 1050, // kB minified, about the 320 kB gzip of size-budget.json: `pnpm size` is the gate
  },
  server: {
    proxy: { '/api': proxy, '/bff': proxy },
  },
  test: { environment: 'jsdom', setupFiles: ['./test/setup.ts'], css: false },
});
