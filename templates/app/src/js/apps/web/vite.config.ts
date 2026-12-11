import { existsSync, readFileSync } from 'node:fs';
import { moderatoI18n } from '@moderato/i18n/vite';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

/** The .NET host (launchSettings.json): sign-in (/bff) and the API are proxied to it in development. */
const host = 'https://localhost:7180';

/** The host writes its OpenAPI document at build: the first path segment of every operation is an API prefix (`/catalog/products` → `/catalog`). */
function apiPrefixes(): string[] {
  const file = new URL('../../../ModeratoApp.Host/openapi/ModeratoApp.Host.json', import.meta.url);
  if (!existsSync(file)) return [];
  const { paths = {} } = JSON.parse(readFileSync(file, 'utf8')) as { paths?: Record<string, unknown> };
  return [...new Set(Object.keys(paths).map((path) => `/${path.split('/')[1] ?? ''}`))].filter((prefix) => prefix !== '/');
}

const proxy = (bypassNavigation: boolean) => ({
  target: host,
  secure: false, // the development certificate
  changeOrigin: true, // the host builds the OIDC redirect uri from the Host header: it must be the registered https://localhost:7180
  // A browser navigation to a path that is both an app route and an API prefix gets the app.
  ...(bypassNavigation && {
    bypass: (request: { headers: { accept?: string } }) => (request.headers.accept?.includes('text/html') ? '/index.html' : undefined),
  }),
});

export default defineConfig({
  plugins: [react(), moderatoI18n({ namespace: 'app' })], // typed message keys from src/locales/en.json
  build: { sourcemap: true, target: 'es2023' },
  server: {
    proxy: { '/bff': proxy(false), ...Object.fromEntries(apiPrefixes().map((prefix) => [prefix, proxy(true)])) },
  },
  test: { environment: 'jsdom', setupFiles: ['./test/setup.ts'], css: false },
});
