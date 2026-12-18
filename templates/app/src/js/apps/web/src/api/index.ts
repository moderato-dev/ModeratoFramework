import { queryScope } from '@moderato-dev/api';

/**
 * The app's own calls: `pnpm api:generate` (after `dotnet build`) writes one typed function per endpoint into `./generated`;
 * import them by operation name from `./generated/index.js` and query them through the scope. `pnpm api:check` fails on drift.
 * Same fetch as the features' clients: CSRF header, traceparent, 401 → login, problem logging.
 */
export const appQueries = queryScope('app');
