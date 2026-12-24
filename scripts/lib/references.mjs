// What docs cite and what code defines: ADR numbers, diagnostic ids, convention-test members (docs-check, ADR-0014).

/** ADR numbers cited as `ADR-NNNN`. */
export const citedAdrs = (text) => new Set([...text.matchAll(/(?<![A-Za-z])ADR-(\d{4})\b/g)].map((m) => m[1]));

const idPattern = /\b(MODID\d{3}|MODL\d{3}|MODS\d{4}|MOD\d{4})((?:\/\d{3,4})*)\b/g;

/** Diagnostic ids cited in docs; `MOD0503/0504` counts as both. */
export const citedDiagnosticIds = (text) => {
  const ids = new Set();
  for (const [, id, more] of text.matchAll(idPattern)) {
    if (/^[A-Z]+0+$/.test(id)) continue; // MOD0000: placeholder in templates
    ids.add(id);
    const prefix = id.replace(/\d+$/, '');
    for (const n of more.split('/').filter(Boolean)) ids.add(prefix + n);
  }
  return ids;
};

/** Diagnostic ids defined as string literals in C# source. */
export const definedDiagnosticIds = (source) =>
  new Set([...source.matchAll(/"(MODID\d{3}|MODL\d{3}|MODS\d{4}|MOD\d{4})"/g)].map((m) => m[1]));

/** The member each row of a `|Rule|Check|…|` table relies on: the last identifier of the backticked check, before any `(`. */
export const conventionChecks = (text) => {
  const names = [];
  let inTable = false;
  for (const line of text.split(/\r?\n/)) {
    if (/^\|Rule\|Check\|/.test(line)) { inTable = true; continue; }
    if (!line.startsWith('|')) { inTable = false; continue; }
    if (!inTable || /^\|-/.test(line)) continue;
    const check = line.split('|')[2]?.match(/`([^`]+)`/)?.[1];
    const name = check?.replace(/\(.*$/, '').split('.').pop();
    if (name) names.push(name);
  }
  return names;
};

/** Public method and property names declared in C# source. */
export const definedMembers = (source) =>
  new Set([...source.matchAll(/\bpublic\s+(?:static\s+)?[\w<>[\],?.]+\s+(\w+)\s*(?:<[^>()]*>)?\s*(?:\(|\{|=>)/g)].map((m) => m[1]));

/** Concrete domain error records C# source declares; in a doc only the framework's own may stand outside an `*Errors` class. */
export const declaredErrors = (source) =>
  new Set([...source.matchAll(/\bsealed record (\w+Error)\b/g)].map((m) => m[1]));

/** Domain errors a doc creates or returns by a flat name instead of `<Aggregate>Errors.<Name>` (#218); type parameters (`TError`) aside. */
export const flatErrors = (text, frameworkErrors) => {
  const names = [...text.matchAll(/(?<![\w.])(?:new |record )(\w+Error)\b|(?<![\w.])(\w+Error)\? Validate\b/g)].map((m) => m[1] ?? m[2]);
  return [...new Set(names)].filter((name) => !frameworkErrors.has(name) && !/^T([A-Z]\w*)?Error$/.test(name));
};

/** Lines of fenced code that put both arguments of `Match` on one line (MOD0108). */
export const oneLineMatches = (text) => {
  const found = [];
  let isCode = false;
  text.split(/\r?\n/).forEach((line, i) => {
    if (/^\s*```/.test(line)) isCode = !isCode;
    else if (isCode && /\.Match\(.*=>.*,/.test(line)) found.push(i + 1);
  });
  return found;
};
