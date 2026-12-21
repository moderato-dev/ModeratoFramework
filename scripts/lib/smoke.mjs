import { rmSync } from 'node:fs';

/**
 * Environment for the dotnet commands of a smoke gate that isolates them in a temp folder: MSBuild node reuse off, so no build node
 * outlives the run and keeps writing into that folder while it is removed (#313).
 */
export const isolatedDotnetEnv = (base, overrides) => ({ ...base, ...overrides, MSBUILDDISABLENODEREUSE: '1' });

/**
 * Removes a smoke gate's temp folder with retries. A cleanup failure only warns: it cannot turn a passed gate into a failure (#313).
 * Returns whether the folder was removed.
 */
export function removeWorkFolder(path, warn = console.warn, remove = rmSync) {
  try {
    remove(path, { recursive: true, force: true, maxRetries: 5, retryDelay: 500 });
    return true;
  } catch (error) {
    warn(`Could not remove ${path} (${error.code ?? error.message}); remove it by hand.`);
    return false;
  }
}
