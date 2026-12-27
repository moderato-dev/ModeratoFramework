//#if (bff)
import { moderatoAccount } from '@moderato-dev/account/vite';
//#endif
import { moderatoI18n } from '@moderato-dev/i18n/vite';
import { browserslistToEsbuild, moderatoBrowserSupport } from '@moderato-dev/shell/vite';
import { moderatoUi } from '@moderato-dev/ui-contracts/vite';
import react from '@vitejs/plugin-react';
import type { ProxyOptions } from 'vite';
import { defineConfig } from 'vitest/config';

/** The .NET host (launchSettings.json): sign-in (/bff) and the API (/api, every module is mounted under it) are proxied to it in development. */
const proxy: ProxyOptions = {
  target: 'https://localhost:7180',
  secure: false, // the development certificate
//#if (singleTenant)
  configure: (server) => {
    server.on('proxyReq', (request) => {
      request.setHeader('host', 'localhost:7180'); // gives the OIDC redirect uri, registered for this port
    });
  },
//#else
  configure: (server) => {
    server.on('proxyReq', (request, incoming) => {
      // The Host header names the tenant (acme.localhost) and gives the OIDC redirect uri, registered for port 7180.
      const { hostname } = new URL(`http://${incoming.headers.host}`);
      request.setHeader('host', `${hostname.endsWith('.localhost') ? hostname : 'localhost'}:7180`);
    });
  },
//#endif
};

export default defineConfig({
  plugins: [
    react(),
    moderatoUi({ combine: ['@moderato-dev/ui-tailwind'] }), // the components behind the UI contracts (ADR-0040)
    moderatoI18n({ namespace: 'app' }), // typed message keys from the base language of languages.json; <noscript> per language
    moderatoBrowserSupport(), // blocks a browser outside .browserslistrc (ADR-0052)
//#if (bff && byPath && !singleTenant)
    moderatoAccount({ tenantPath: '/t/{tenant}' }), // the sign-in pages, account/: a second bundle (ADR-0069)
//#elseif (bff)
    moderatoAccount(), // the sign-in pages, account/: a second bundle (ADR-0069)
//#endif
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
//#if (byPath && !singleTenant)
      '^/t/[^/]+/(api|bff)/': proxy, // tenants.UsePath("/t/{tenant}") in Setup/Platform.cs
//#endif
    },
  },
  test: { environment: 'jsdom', setupFiles: ['./test/setup.ts'], css: false },
});
