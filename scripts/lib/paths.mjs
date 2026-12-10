import { fileURLToPath } from 'node:url';
import { dirname, join, relative } from 'node:path';

/** Repo root, given the `import.meta.url` of a file directly inside `scripts/`. */
export const repoRoot = (metaUrl) => join(dirname(fileURLToPath(metaUrl)), '..');

/** Forward-slash form of any path; the only form used in output, links and matching. */
export const toPosix = (p) => p.replace(/\\/g, '/');

export const relPosix = (root, p) => toPosix(relative(root, p));
