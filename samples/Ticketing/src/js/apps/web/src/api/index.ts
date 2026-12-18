import { queryScope } from '@moderato-dev/api';

/**
 * The app's own calls: functions per endpoint in `./generated` (`pnpm api:generate` after `dotnet build`; `pnpm api:check` fails on drift),
 * queried through the scope. Same fetch as the features' clients: CSRF header, traceparent, 401 → login, problem logging.
 */
export const appQueries = queryScope('app');
