import type { RuntimeConfig } from './config.js';

const placeholder = '{tenant}';

/** `tenantPath` of `config.json`: whole segments, one of them `{tenant}`. */
export const isTenantPath = (value: unknown): value is string =>
  typeof value === 'string' &&
  value.startsWith('/') &&
  !value.endsWith('/') &&
  value.split('/').filter((segment) => segment === placeholder).length === 1;

/** The start of `pathname` that names the tenant (`/t/acme`, format `/t/{tenant}`); `''` when it names none. */
export function tenantBaseOf(tenantPath: string | undefined, pathname: string): string {
  if (tenantPath === undefined) {
    return '';
  }
  const format = tenantPath.split('/');
  const base = pathname.split('/').slice(0, format.length);
  const matches = format.every((segment, i) =>
    segment === placeholder ? /^[a-z0-9-]+$/.test(base[i] ?? '') : segment === base[i],
  );
  return matches ? base.join('/') : '';
}

/** The API and the BFF of that tenant: both under its path. The API also under that of the unit; a session has no unit. */
export const inTenant = (config: RuntimeConfig, base: string, unitBase = ''): RuntimeConfig =>
  base + unitBase === ''
    ? config
    : {
        ...config,
        apiBaseUrl: config.apiBaseUrl.replace(/\/$/, '') + base + unitBase,
        bffBaseUrl: config.bffBaseUrl + base,
      };
