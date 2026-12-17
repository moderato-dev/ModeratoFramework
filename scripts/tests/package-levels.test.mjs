// ADR-0042: a package references only lower levels. Same level: level 0 any level-0 package; level 1 own family,
// another family's .Abstractions or a foundation (Domain, Context, Modularity, Localization); level 2 own family only;
// level 3 own module, another module only through its .Contracts. Bundles (Layer.*) and tooling stand outside.
// Reads the real graph: src/dotnet/*/*.csproj references to Moderato.*, src/js/packages/*/package.json @moderato/* deps and peers.
import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { join, basename } from 'node:path';
import { repoRoot } from '../lib/paths.mjs';
import { packageLevel, levelRuleViolation } from '../lib/packages.mjs';

const root = join(repoRoot(import.meta.url), '..');

// Temporary: the two violations ADR-0042 found; #118 moves the types and removes these entries.
const EXCEPTIONS = new Set([
  'Moderato.EntityFrameworkCore.Auditing -> Moderato.Modules.Audit.Contracts', // upward: AuditRecordedIntegrationEvent moves to Auditing.Primitives (#118)
  'Moderato.EntityFrameworkCore.Idempotency -> Moderato.AspNetCore.Idempotency', // sideways: IIdempotencyStore moves to Idempotency.Abstractions (#118)
]);

// Only the csproj itself: the Moderato.Analyzers reference from Directory.Build.targets is tooling and not read.
function dotnetGraph() {
  const dir = join(root, 'src', 'dotnet');
  const graph = new Map();
  for (const name of readdirSync(dir)) {
    const csproj = join(dir, name, `${name}.csproj`);
    if (!name.startsWith('Moderato.') || !existsSync(csproj)) continue;
    const text = readFileSync(csproj, 'utf8');
    const refs = [
      ...[...text.matchAll(/<ProjectReference\b[^>]*\bInclude="([^"]+)"/g)].map(([, path]) => basename(path.replaceAll('\\', '/'), '.csproj')),
      ...[...text.matchAll(/<PackageReference\b[^>]*\bInclude="([^"]+)"/g)].map(([, id]) => id),
    ].filter((ref) => ref.startsWith('Moderato.'));
    graph.set(name, [...new Set(refs)]);
  }
  return graph;
}

function jsGraph() {
  const dir = join(root, 'src', 'js', 'packages');
  const graph = new Map();
  for (const name of readdirSync(dir)) {
    const manifest = join(dir, name, 'package.json');
    if (!existsSync(manifest)) continue;
    const json = JSON.parse(readFileSync(manifest, 'utf8'));
    const deps = Object.keys({ ...json.dependencies, ...json.peerDependencies, ...json.optionalDependencies });
    graph.set(json.name, deps.filter((dep) => dep.startsWith('@moderato/')));
  }
  return graph;
}

const graph = new Map([...dotnetGraph(), ...jsGraph()]);

test('the graph covers both ecosystems', () => {
  assert.ok(graph.has('Moderato.Results'), 'src/dotnet read');
  assert.ok(graph.has('@moderato/shell'), 'src/js/packages read');
});

describe('every framework package has a level (scripts/lib/packages.mjs)', () => {
  for (const id of graph.keys()) test(`${id} has a level`, () => assert.notEqual(packageLevel(id), undefined, `${id}: add it to the level table in scripts/lib/packages.mjs`));
});

describe('a package references only lower levels (ADR-0042)', () => {
  for (const [from, refs] of graph) test(`${from} keeps the level rule`, () => {
    const violations = refs.filter((to) => !EXCEPTIONS.has(`${from} -> ${to}`)).map((to) => levelRuleViolation(from, to)).filter(Boolean);
    assert.deepEqual(violations, []);
  });
  test('every temporary exception still occurs (remove it once fixed)', () => {
    const edges = new Set([...graph].flatMap(([from, refs]) => refs.map((to) => `${from} -> ${to}`)));
    assert.deepEqual([...EXCEPTIONS].filter((e) => !edges.has(e) || !levelRuleViolation(...e.split(' -> '))), []);
  });
});
