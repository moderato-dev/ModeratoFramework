// Pure helpers for scripts/pack-local.mjs and scripts/pack-smoke.mjs.

/** Path from the output of `dotnet nuget locals global-packages --list`. */
export function globalPackagesFolder(stdout) {
  const match = stdout.match(/global-packages:\s*(.+?)\s*$/m);
  if (!match) throw new Error(`Unexpected output from 'dotnet nuget locals global-packages --list': ${stdout}`);
  return match[1];
}

/** Moderato package folders in the global packages folder (NuGet lower-cases ids, but don't rely on it). */
export const moderatoCacheEntries = (names) => names.filter((n) => /^moderato\./i.test(n));

/**
 * Outputs of the smoke consumer that pin the previous local pack: lock files and bin/obj folders.
 * Every local pack of the same version gets a new content hash, so they must go before each restore.
 * Takes root-relative POSIX file paths (see walk.mjs); returns files and folders to delete.
 */
export function staleSmokeOutputs(files) {
  const out = [];
  for (const f of files) {
    const dir = f.match(/^((?:[^/]+\/)*?(?:obj|bin))\//)?.[1];
    const target = f.endsWith('packages.lock.json') ? f : dir;
    if (target && !out.includes(target)) out.push(target);
  }
  return out;
}
