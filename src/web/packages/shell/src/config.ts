import { environmentTones, type AppEnvironment, type EnvironmentTone } from './environment.js';
import { isTenantPath } from './tenant-path.js';
import { isUnitPath } from './unit-path.js';

/** The settings an app reads at startup from `/config.json`: one build, any environment. */
export interface RuntimeConfig {
  /** Base URL of the API behind the BFF, e.g. `/api` (same origin: the cookie and CSRF header go along). */
  apiBaseUrl: string;
  /** Base URL of the BFF endpoints (`/bff/user`, `/bff/login`, …). Default: same origin (`''`). */
  bffBaseUrl: string;
  /** Minutes without activity before the shell signs the user out. `0` disables it (default: the session lasts, ADR-0047); set it for shared devices. */
  idleTimeoutMinutes: number;
  /** Where Core Web Vitals and client errors are beaconed. Absent: console only. */
  telemetryEndpoint?: string;
  /** The host's environment and its banner settings (ADR-0054). Absent: the shell reads the `Moderato-Environment` header of API responses. */
  environment?: AppEnvironment;
  /** Where the URL names the tenant (`/t/{tenant}`, ADR-0064); the host adds it. Absent: not in the path. */
  tenantPath?: string;
  /** Where the URL names the unit, behind the tenant (`/w/{workspace}/p/{project}`, ADR-0065); the host adds it. Absent: no units in the path. */
  unitPaths?: readonly string[];
  /** App-specific settings, validated by the app. */
  [key: string]: unknown;
}

export class RuntimeConfigError extends Error {
  override readonly name = 'RuntimeConfigError';
}

const isRecord = (value: unknown): value is Record<string, unknown> =>
  typeof value === 'object' && value !== null && !Array.isArray(value);

/** Validates the raw JSON and applies defaults; the message names every problem at once. */
export function parseRuntimeConfig(raw: unknown): RuntimeConfig {
  if (!isRecord(raw)) {
    throw new RuntimeConfigError('config.json must contain a JSON object.');
  }
  const problems: string[] = [];
  const {
    apiBaseUrl,
    bffBaseUrl = '',
    idleTimeoutMinutes = 0,
    telemetryEndpoint,
    environment,
    tenantPath,
    unitPaths,
  } = raw;
  if (typeof apiBaseUrl !== 'string' || apiBaseUrl === '') {
    problems.push('apiBaseUrl must be a non-empty string');
  }
  if (typeof bffBaseUrl !== 'string') {
    problems.push('bffBaseUrl must be a string');
  }
  if (
    typeof idleTimeoutMinutes !== 'number' ||
    !Number.isFinite(idleTimeoutMinutes) ||
    idleTimeoutMinutes < 0
  ) {
    problems.push('idleTimeoutMinutes must be a number ≥ 0');
  }
  if (telemetryEndpoint !== undefined && typeof telemetryEndpoint !== 'string') {
    problems.push('telemetryEndpoint must be a string');
  }
  if (tenantPath !== undefined && !isTenantPath(tenantPath)) {
    problems.push('tenantPath must be a path with one {tenant} segment, such as /t/{tenant}');
  }
  if (unitPaths !== undefined && !(Array.isArray(unitPaths) && unitPaths.every(isUnitPath))) {
    problems.push('unitPaths must be a list of paths such as /w/{workspace}/p/{project}');
  }
  if (environment !== undefined) {
    problems.push(...environmentProblems(environment));
  }
  if (problems.length > 0) {
    throw new RuntimeConfigError(`Invalid config.json: ${problems.join('; ')}.`);
  }
  return {
    ...raw,
    apiBaseUrl: apiBaseUrl as string,
    bffBaseUrl: (bffBaseUrl as string).replace(/\/$/, ''),
    idleTimeoutMinutes: idleTimeoutMinutes as number,
    ...(environment === undefined ? {} : { environment: environment as AppEnvironment }),
  };
}

function environmentProblems(environment: unknown): string[] {
  if (!isRecord(environment)) {
    return ['environment must be an object'];
  }
  const { name, label, tone, isBannerShown } = environment;
  const problems: string[] = [];
  if (typeof name !== 'string' || name === '') {
    problems.push('environment.name must be a non-empty string');
  }
  if (label !== undefined && typeof label !== 'string') {
    problems.push('environment.label must be a string');
  }
  if (tone !== undefined && !environmentTones.includes(tone as EnvironmentTone)) {
    problems.push(`environment.tone must be one of ${environmentTones.join(', ')}`);
  }
  if (isBannerShown !== undefined && typeof isBannerShown !== 'boolean') {
    problems.push('environment.isBannerShown must be a boolean');
  }
  return problems;
}

/** Fetches `/config.json` without caching, so a redeployed config applies on the next load. */
export async function loadRuntimeConfig(
  url = '/config.json',
  fetchImpl: typeof fetch = fetch,
): Promise<RuntimeConfig> {
  const response = await fetchImpl(url, {
    cache: 'no-store',
    headers: { accept: 'application/json' },
  });
  if (!response.ok) {
    throw new RuntimeConfigError(`Could not load ${url}: HTTP ${String(response.status)}.`);
  }
  return parseRuntimeConfig(await response.json());
}
