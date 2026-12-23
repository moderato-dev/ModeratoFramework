// Whether the local packs (.nuget-local/, .npm-local/) are current (#128): pack-local(-js) writes a hash of the pack inputs next to
// its output; template-smoke skips a pack whose stamp still matches the working tree.
import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

/** Stamp file in each local feed. */
export const PACK_STAMP = '.inputs-sha256';

// Not packed: docs, skills, samples, tests, scripts, CI, the devcontainer and root docs. Conservative: everything else is an input.
// Exception: the package references under claude/ are the packed package READMEs (src/dotnet/Directory.Build.props).
const packedReadmes = /^claude\/plugins\/moderato-dotnet\/skills\/packages\/references\//;
const notInputs = /^(docs|claude|samples|tests|scripts|\.github|\.devcontainer|\.claude-plugin|src\/devcontainer|src\/dotnet\/Modules\/[^/]+\/[^/]+\.Tests)\/|^[^/]+\.md$|^(llms\.txt|cliff\.toml|LICENSE)$/;

/** Root-relative POSIX path of a tracked or untracked (not ignored) file. */
export const isPackInput = (file) => packedReadmes.test(file) || !notInputs.test(file);

/** sha256 over the sorted paths and their contents; `read(file)` returns the content, a missing file counts as a change. */
export function packInputsHash(files, read) {
  const hash = createHash('sha256');
  for (const file of [...files].sort()) {
    hash.update(`${file}\0`);
    try { hash.update(read(file)); }
    catch (error) {
      if (error.code !== 'ENOENT') throw error;
      hash.update('\0missing');
    }
    hash.update('\0');
  }
  return hash.digest('hex');
}

export const packIsCurrent = (stamp, hash) => (stamp ?? '').trim() === hash;

/** Hash of the pack inputs in the working tree (tracked and untracked, not ignored files; uncommitted changes count). */
export function currentPackInputsHash(root) {
  const files = execFileSync('git', ['ls-files', '-z', '--cached', '--others', '--exclude-standard'], { cwd: root, encoding: 'utf8', maxBuffer: 64 * 1024 * 1024 })
    .split('\0').filter((f) => f && isPackInput(f));
  return packInputsHash([...new Set(files)], (f) => readFileSync(join(root, f)));
}

export function readPackStamp(feed) {
  try { return readFileSync(join(feed, PACK_STAMP), 'utf8'); }
  catch { return undefined; }
}

export const writePackStamp = (feed, hash) => writeFileSync(join(feed, PACK_STAMP), `${hash}\n`);
