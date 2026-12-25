import { resolve } from 'node:path';
import type { Plugin } from 'vite';
import { pages } from '../address.js';
import { inlineScripts, scriptHashes } from './inline-scripts.js';

export interface ModeratoAccountOptions {
  /** The app's `tenants.UsePath(…)`, e.g. `/t/{tenant}`: the dev server shows the pages under it too. */
  tenantPath?: string;
}

const html = 'account/index.html';
const environmentName = 'account';

// The addresses of `address.ts`, also under the tenant's path.
function isAccountPage(pathname: string, tenantPath: string | undefined): boolean {
  const tenant = tenantPath?.replace('{tenant}', '[a-z0-9-]+');
  const paths = Object.values(pages).join('|');
  return new RegExp(`^(${tenant ?? ''})?(${paths})/?$`).test(pathname);
}

/**
 * Builds `account/index.html` as a second bundle in `dist/account` (ADR-0069): every script inline, so the host's
 * policy allows exactly those, by the hashes in `script-hashes.json`. The dev server shows the pages at their addresses.
 */
export function moderatoAccount({ tenantPath }: ModeratoAccountOptions = {}): Plugin {
  let publicDir = '';
  return {
    name: 'moderato-account',
    enforce: 'post',
    config: (config, { command }) =>
      command === 'serve'
        ? undefined
        : {
            builder: {
              async buildApp(builder) {
                for (const name of ['client', environmentName]) {
                  const environment = builder.environments[name];
                  if (environment) {
                    await builder.build(environment); // one after the other: the first empties dist
                  }
                }
              },
            },
            environments: {
              [environmentName]: {
                consumer: 'client',
                build: {
                  assetsDir: 'account/assets',
                  copyPublicDir: false,
                  emptyOutDir: false,
                  modulePreload: false,
                  sourcemap: false,
                  rolldownOptions: {
                    input: resolve(config.root ?? process.cwd(), html),
                    output: { codeSplitting: false },
                  },
                },
              },
            },
          },
    configResolved(config) {
      publicDir = config.publicDir;
    },
    configureServer(server) {
      server.middlewares.use((request, _response, next) => {
        const [pathname = '', query] = (request.url ?? '').split('?');
        if (isAccountPage(pathname, tenantPath)) {
          request.url = `/${html}${query === undefined ? '' : `?${query}`}`;
        }
        next();
      });
    },
    generateBundle: {
      order: 'post',
      handler(_options, bundle) {
        const page = bundle[html];
        if (this.environment.name !== environmentName || page?.type !== 'asset') {
          return;
        }
        const source = inlineScripts(String(page.source), bundle, publicDir);
        page.source = source;
        this.emitFile({
          type: 'asset',
          fileName: 'account/script-hashes.json',
          source: JSON.stringify(scriptHashes(source)),
        });
        for (const [fileName, file] of Object.entries(bundle)) {
          if (file.type === 'chunk' || !fileName.startsWith('account/')) {
            // eslint-disable-next-line @typescript-eslint/no-dynamic-delete -- how Rollup drops a file
            delete bundle[fileName];
          }
        }
      },
    },
  };
}
