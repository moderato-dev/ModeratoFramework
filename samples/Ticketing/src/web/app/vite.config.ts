import { moderatoAccount } from '@moderato-dev/account/vite';
import { moderatoI18n } from '@moderato-dev/i18n/vite';
import { browserslistToEsbuild, moderatoBrowserSupport } from '@moderato-dev/shell/vite';
import { moderatoUi } from '@moderato-dev/ui-contracts/vite';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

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
    moderatoBrowserSupport(), // blocks a browser outside .browserslistrc (ADR-0052)
    moderatoAccount(), // the sign-in pages, account/: a second bundle (ADR-0069)
  ],
  build: {
    sourcemap: true,
    target: browserslistToEsbuild(), // the same list
  },
  server: {
    proxy: {
      '/api': proxy,
      '/bff': proxy,
      '/config.json': proxy, // the host adds the tenant and unit paths
      '^/v/[^/]+/api/': proxy, // UsePath<Venue>("/v/{venue}") in Setup/Platform.cs
    },
  },
  test: { environment: 'jsdom', setupFiles: ['./test/setup.ts'], css: false },
});
