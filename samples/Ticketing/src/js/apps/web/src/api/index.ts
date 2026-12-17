import { appApi } from '@moderato-dev/shell';
import type { paths } from './schema.gen.js';

/**
 * The host's API, typed from its OpenAPI document (`pnpm api:generate` after `dotnet build`; `pnpm api:check` fails on drift).
 * Same instance as the features' clients: CSRF header, traceparent, 401 → login, problem logging.
 */
export const api = appApi<paths>();
