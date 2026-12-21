// Snippets: regions of compiled Banking code injected into fenced blocks of the docs (ADR-0014).
// Source:  `// <snippet:name>` … `// </snippet:name>` (or `<!-- <snippet:name> -->` in XML files); flag `keep-docs`
//          (`// <snippet:name keep-docs>`) keeps XML doc comments; `// <snippet-hide> text` … `// </snippet-hide>` becomes
//          one `// … text` line (`<snippet-hide:name>` … `</snippet-hide:name>`: only in region `name`).
// Docs:    `<!-- snippet: name [name…] -->` on the line before a fenced block; the block is replaced.
import { posix } from 'node:path';
import { normalizeEol, matchEol } from './frontmatter.mjs';

const regionMarker = /^\s*(?:\/\/|#|<!--)\s*<(\/?)snippet:([A-Za-z0-9][\w.-]*)((?:\s+[\w-]+)*)>\s*(?:-->)?\s*$/;
const hideStart = /^(\s*(?:\/\/|#|<!--)\s*)<snippet-hide(?::([\w.-]+))?>(.*)$/;
const hideEnd = /^\s*(?:\/\/|#|<!--)\s*<\/snippet-hide(?::([\w.-]+))?>\s*(?:-->)?\s*$/;
const reference = /^<!--\s*snippet:\s*([^>]+?)\s*-->\s*$/;
const fence = /^\s*```/;

/** Every region in a source text: name → its lines (nested region markers kept) and the flags after its name. */
export function extractRegions(text) {
  const regions = new Map();
  const errors = [];
  const open = new Map();
  const duplicates = new Set();
  normalizeEol(text).split('\n').forEach((line, index, all) => {
    const m = line.match(regionMarker);
    if (!m) return;
    const [, end, name, flags] = m;
    if (!end) {
      if (regions.has(name) || open.has(name)) {
        errors.push(`region ${name} is defined twice`);
        duplicates.add(name);
      } else open.set(name, { index, flags: new Set(flags.trim().split(/\s+/).filter(Boolean)) });
      return;
    }
    if (!open.has(name)) {
      if (duplicates.delete(name)) return;
      errors.push(`region ${name} ends without a start`);
      return;
    }
    const start = open.get(name);
    regions.set(name, { lines: all.slice(start.index + 1, index), flags: start.flags });
    open.delete(name);
  });
  for (const name of open.keys()) errors.push(`region ${name} is not closed`);
  return { regions, errors };
}

const isXml = (label) => /\.(csproj|props|targets|xml)$/.test(label);

/**
 * The text injected for region `name`: nested markers dropped, hidden parts collapsed (`<snippet-hide:name>` only in that
 * region), XML doc comments dropped (flag `keep-docs` keeps them), dedented, file label on top.
 */
export function renderSnippet(region, label, flags = new Set(), name = undefined) {
  const out = [];
  let hiding = false;
  const appliesHere = (scope) => scope === undefined || scope === name;
  for (const line of region) {
    if (hiding) {
      const end = line.match(hideEnd);
      if (end && appliesHere(end[1])) hiding = false;
      continue;
    }
    const hide = line.match(hideStart);
    if (hide) {
      if (appliesHere(hide[2])) {
        out.push(`${hide[1]}…${hide[3]}`.trimEnd());
        hiding = true;
      }
      continue;
    }
    if (regionMarker.test(line) || hideEnd.test(line)) continue;
    if (!flags.has('keep-docs') && /^\s*\/\/\//.test(line)) {
      if (out.at(-1) !== null) out.push(null); // where docs were dropped
      continue;
    }
    out.push(line);
  }
  const oneLiner = (l) => /[;,]\s*$/.test(l ?? '');
  for (let i = out.length - 1; i >= 0; i--) {
    if (out[i] !== null) continue;
    if (out[i - 1] === '' && oneLiner(out[i - 2]) && oneLiner(out[i + 1])) out.splice(i - 1, 2);
    else out.splice(i, 1);
  }
  const indent = Math.min(...out.filter((l) => l.trim()).map((l) => l.match(/^\s*/)[0].length));
  const body = out.map((l) => (l.trim() ? l.slice(indent) : ''));
  while (body.length && !body[0]) body.shift();
  while (body.length && !body.at(-1)) body.pop();
  if (isXml(label)) return [`<!-- ${label} -->`, ...body].join('\n');
  const lead = /^\/\/ (?!\/)(.*)$/;
  let comments = 0;
  while (comments < body.length && lead.test(body[comments])) comments++;
  if (comments) {
    const text = body.slice(0, comments).map((l) => l.match(lead)[1]).join(' ');
    return [`// ${label} — ${text}`, ...body.slice(comments)].join('\n');
  }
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
