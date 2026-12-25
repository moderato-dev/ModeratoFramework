import { lazyRouteComponent } from '@tanstack/react-router';

/** The file of a page could not be loaded: gone after a deploy, or no connection. */
export class PageFileError extends Error {
  override readonly name = 'PageFileError';

  constructor(cause: unknown) {
    super('The file of the page could not be loaded.', { cause });
  }
}

// Chrome, Firefox, Safari, and Vite for the page's stylesheet.
const missingFile =
  /^(Failed to fetch dynamically imported module|error loading dynamically imported module|Importing a module script failed|Unable to preload CSS)/;

const isMissingFile = (error: unknown): boolean =>
  error instanceof Error && missingFile.test(error.message);

/**
 * A file a route loader needs, loaded on navigation: `await loadFile(() => import('./queries.js'))`. When the file is
 * gone after a deploy the page offers a refresh, as with `lazyPage`.
 */
export async function loadFile<TFile>(importer: () => Promise<TFile>): Promise<TFile> {
  try {
    return await importer();
  } catch (error) {
    throw isMissingFile(error) ? new PageFileError(error) : error;
  }
}

/**
 * A page in its own file, loaded on navigation: `component: lazyPage(() => import('./pages/X/XPage.js'), 'XPage')`.
 * When the file is gone after a deploy the page offers a refresh; `lazyRouteComponent` would reload the tab by itself.
 */
export const lazyPage: typeof lazyRouteComponent = (importer, exportName) =>
  lazyRouteComponent(() => loadFile(importer), exportName);
