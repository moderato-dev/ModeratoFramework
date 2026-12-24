import type { RuntimeConfig } from './config.js';
import { tenantBaseOf } from './tenant-path.js';

const slug = /^[a-z0-9-]+$/;
const isPlaceholder = (segment: string) => /^\{[a-z][A-Za-z0-9]*\}$/.test(segment);

/** One of `unitPaths` of `config.json`: per level fixed segments, then the slug (`/w/{workspace}/p/{project}`). */
export const isUnitPath = (value: unknown): value is string => {
  if (typeof value !== 'string' || !value.startsWith('/')) {
    return false;
  }
  const segments = value.split('/').slice(1);
  return (
    segments.every((segment) => isPlaceholder(segment) || /^[^{}]+$/.test(segment)) &&
    segments.every(
      (segment, i) => !isPlaceholder(segment) || (i > 0 && !isPlaceholder(segments[i - 1] ?? '')),
    ) &&
    isPlaceholder(segments.at(-1) ?? '')
  );
};

/** The start of a path per level of `format` that it names: `/w/core/p/studio/items` → `['/w/core', '/w/core/p/studio']`. */
function levelsOf(format: string, pathname: string): string[] {
  const path = pathname.split('/');
  const levels: string[] = [];
  for (const [i, segment] of format.split('/').entries()) {
    const value = path[i] ?? '';
    const isMatch = isPlaceholder(segment)
      ? slug.test(value)
      : segment.toLowerCase() === value.toLowerCase();
    if (!isMatch) {
      break;
    }
    if (isPlaceholder(segment)) {
      levels.push(path.slice(0, i + 1).join('/'));
    }
  }
  return levels;
}

/** The levels of the format that fits best; as the server chooses it: the one that names most levels. */
function unitLevels(formats: readonly string[], pathname: string): string[] {
  return formats
    .map((format) => levelsOf(format, pathname))
    .reduce((best, levels) => (levels.length > best.length ? levels : best), []);
}

/** The start of `pathname` (behind the tenant) that names units (`/w/core/p/studio`); `''` when it names none. */
export const unitBaseOf = (formats: readonly string[] | undefined, pathname: string): string =>
  unitLevels(formats ?? [], pathname).at(-1) ?? '';

/** Where the page is: `/t/acme` + `/w/core/p/studio` + `/items`. */
export interface PageAddress {
  tenantBase: string;
  unitBase: string;
  /** Starts with `/`. */
  page: string;
}

export function pageAddress(
  config: Pick<RuntimeConfig, 'tenantPath' | 'unitPaths'>,
  pathname: string,
): PageAddress {
  const tenantBase = tenantBaseOf(config.tenantPath, pathname);
  const rest = pathname.slice(tenantBase.length);
  const unitBase = unitBaseOf(config.unitPaths, rest);
  return { tenantBase, unitBase, page: rest.slice(unitBase.length) || '/' };
}

/** `unitBase` up to `level` (0 = highest), with another slug there: a sibling of that unit. */
export function siblingBase(
  formats: readonly string[],
  unitBase: string,
  level: number,
  siblingSlug: string,
): string {
  const base = unitLevels(formats, unitBase)[level] ?? unitBase;
  return base.slice(0, base.lastIndexOf('/') + 1) + siblingSlug;
}
