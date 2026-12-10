/** Line endings never matter to the checks: normalise to LF before parsing. */
export const normalizeEol = (text) => text.replace(/\r\n?/g, '\n');

export const lineCount = (text) => normalizeEol(text).split('\n').length;

export function parseFrontmatter(text) {
  const fm = normalizeEol(text).match(/^---\n([\s\S]*?)\n---/)?.[1] ?? '';
  return { name: fm.match(/^name: (.+)$/m)?.[1]?.trim(), description: fm.match(/^description: (.+)$/m)?.[1]?.trim() };
}

export const markdownTitle = (text, fallback) => (normalizeEol(text).match(/^# (.+)$/m)?.[1] ?? fallback).trim();

export const sameIgnoringEol = (a, b) => normalizeEol(a) === normalizeEol(b);

/** Re-applies the line-ending style of `existing` to LF `text` (CRLF files stay CRLF). */
export const matchEol = (text, existing) => (existing.includes('\r\n') ? text.replace(/\n/g, '\r\n') : text);
