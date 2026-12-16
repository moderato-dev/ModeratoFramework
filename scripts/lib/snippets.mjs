// Snippets: regions of compiled Banking code injected into fenced blocks of the docs (ADR-0014).
// Source:  `// <snippet:name>` … `// </snippet:name>` (or `<!-- <snippet:name> -->` in XML files);
//          inside, `// <snippet-hide> text` … `// </snippet-hide>` becomes one `// … text` line.
// Docs:    `<!-- snippet: name [name…] -->` on the line before a fenced block; the block is replaced.
import { posix } from 'node:path';
import { normalizeEol, matchEol } from './frontmatter.mjs';

const regionMarker = /^\s*(?:\/\/|#|<!--)\s*<(\/?)snippet:([A-Za-z0-9][\w.-]*)>\s*(?:-->)?\s*$/;
const hideStart = /^(\s*(?:\/\/|#|<!--)\s*)<snippet-hide>(.*)$/;
const hideEnd = /^\s*(?:\/\/|#|<!--)\s*<\/snippet-hide>\s*(?:-->)?\s*$/;
const reference = /^<!--\s*snippet:\s*([^>]+?)\s*-->\s*$/;
const fence = /^\s*```/;

/** Every region in a source text: name → its lines (nested region markers kept). */
export function extractRegions(text) {
  const regions = new Map();
  const errors = [];
  const open = new Map();
  const duplicates = new Set();
  normalizeEol(text).split('\n').forEach((line, index, all) => {
    const m = line.match(regionMarker);
    if (!m) return;
    const [, end, name] = m;
    if (!end) {
      if (regions.has(name) || open.has(name)) {
        errors.push(`region ${name} is defined twice`);
        duplicates.add(name);
      } else open.set(name, index);
      return;
    }
    if (!open.has(name)) {
      if (duplicates.delete(name)) return;
      errors.push(`region ${name} ends without a start`);
      return;
    }
    regions.set(name, all.slice(open.get(name) + 1, index));
    open.delete(name);
  });
  for (const name of open.keys()) errors.push(`region ${name} is not closed`);
  return { regions, errors };
}

const isXml = (label) => /\.(csproj|props|targets|xml)$/.test(label);

/** The text injected for a region: nested markers dropped, hidden parts collapsed, dedented, file label on top. */
export function renderSnippet(region, label) {
  const out = [];
  let hiding = false;
  for (const line of region) {
    if (hiding) {
      if (hideEnd.test(line)) hiding = false;
      continue;
    }
    const hide = line.match(hideStart);
    if (hide) {
      out.push(`${hide[1]}…${hide[2]}`.trimEnd());
      hiding = true;
      continue;
    }
    if (!regionMarker.test(line)) out.push(line);
  }
  const indent = Math.min(...out.filter((l) => l.trim()).map((l) => l.match(/^\s*/)[0].length));
  const body = out.map((l) => (l.trim() ? l.slice(indent) : ''));
  if (isXml(label)) return [`<!-- ${label} -->`, ...body].join('\n');
  const comment = body[0]?.match(/^\/\/ (?!\/)(.*)$/);
  if (comment) return [`// ${label} — ${comment[1]}`, ...body.slice(1)].join('\n');
  return [`// ${label}`, ...body].join('\n');
}

/** Replaces each fenced block preceded by `<!-- snippet: … -->` with the rendered snippets. */
export function injectSnippets(markdown, render) {
  const lines = normalizeEol(markdown).split('\n');
  const out = [];
  const used = new Set();
  const missing = [];
  for (let i = 0; i < lines.length; i++) {
    out.push(lines[i]);
    const ref = lines[i].match(reference);
    if (!ref || !fence.test(lines[i + 1] ?? '')) continue;
    const close = lines.findIndex((l, j) => j > i + 1 && fence.test(l));
    if (close < 0) continue;
    const names = ref[1].split(/[\s,]+/).filter(Boolean);
    const texts = names.map((name) => [name, render(name)]);
    const absent = texts.filter(([, t]) => t === undefined).map(([n]) => n);
    names.forEach((n) => used.add(n));
    if (absent.length) {
      missing.push(...absent);
      continue;
    }
    out.push(lines[i + 1], texts.map(([, t]) => t).join('\n\n'), lines[close]);
    i = close;
  }
  return { text: matchEol(out.join('\n'), markdown), used, missing };
}

/** A file's path from the folder that holds its project folder: `Banking.Domain/Accounts/Account.cs`. */
export function projectLabel(file, projectDirs) {
  for (let dir = posix.dirname(file); dir !== '.' && dir !== '/'; dir = posix.dirname(dir))
    if (projectDirs.has(dir)) return posix.relative(posix.dirname(dir), file);
  return posix.basename(file);
}
