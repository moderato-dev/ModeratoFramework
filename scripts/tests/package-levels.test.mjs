// ADR-0042: a package references only lower levels. Same level: level 0 any level-0 package; level 1 own family,
// another family's .Abstractions or a foundation (Domain, Context, Modularity, Localization); level 2 own family only;
// level 3 own module, another module only through its .Contracts. Bundles (Layer.*) and tooling stand outside.
// Reads the real graph: every package csproj under src/dotnet references to Moderato.*, every @moderato-dev/* package.json its @moderato-dev/* deps and peers.
import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join, basename } from 'node:path';
import { repoRoot } from '../lib/paths.mjs';
import { packageLevel, levelRuleViolation, packagePaths, descriptionViolation } from '../lib/packages.mjs';
import { packageIds } from '../lib/package-ids.mjs';
import { jsManifests } from '../lib/jspackages.mjs';

const root = join(repoRoot(import.meta.url), '..');

// Only the csproj itself: the Moderato.Analyzers reference from Directory.Build.targets is tooling and not read.
function dotnetGraph() {
  const graph = new Map();
  for (const name of packageIds(root)) {
    const text = readFileSync(join(root, packagePaths(name).project), 'utf8');
    const refs = [
      ...[...text.matchAll(/<ProjectReference\b[^>]*\bInclude="([^"]+)"/g)].map(([, path]) => basename(path.replaceAll('\\', '/'), '.csproj')),
      ...[...text.matchAll(/<PackageReference\b[^>]*\bInclude="([^"]+)"/g)].map(([, id]) => id),
    ].filter((ref) => ref.startsWith('Moderato.'));
    graph.set(name, [...new Set(refs)]);
  }
  return graph;
}

function jsGraph() {
  const graph = new Map();
  for (const manifest of jsManifests(root)) {
    const json = JSON.parse(readFileSync(join(root, manifest), 'utf8'));
    if (!json.name.startsWith('@moderato-dev/')) continue;
    const deps = Object.keys({ ...json.dependencies, ...json.peerDependencies, ...json.optionalDependencies });
    graph.set(json.name, deps.filter((dep) => dep.startsWith('@moderato-dev/')));
  }
  return graph;
}

const graph = new Map([...dotnetGraph(), ...jsGraph()]);

test('the graph covers both ecosystems', () => {
  assert.ok(graph.has('Moderato.Results'), 'src/dotnet read');
  assert.ok(graph.has('Moderato.Modules.Audit'), 'src/dotnet/Modules read');
  assert.ok(graph.has('@moderato-dev/shell'), 'src/web/packages read');
});

describe('every framework package has a level (scripts/lib/packages.mjs)', () => {
  for (const id of graph.keys()) test(`${id} has a level`, () => assert.notEqual(packageLevel(id), undefined, `${id}: add it to the level table in scripts/lib/packages.mjs`));
});

describe('a package references only lower levels (ADR-0042)', () => {
  for (const [from, refs] of graph) test(`${from} keeps the level rule`, () => {
    const violations = refs.map((to) => levelRuleViolation(from, to)).filter(Boolean);
    assert.deepEqual(violations, []);
  });
});

// MOD0503/MOD0504 (analyzer) and ModuleConventions (architecture tests) cannot read this table at run time: they accept
// `Moderato.*.Primitives` by pattern and name the rest; the named packages must be level 0 + Moderato.Domain + the bundles.
describe('the allowed lists of Domain and Domain.Shared follow the level table (ADR-0042)', () => {
  const expected = [
    ...[...graph.keys()].filter((id) => id.startsWith('Moderato.') && packageLevel(id) === 0 && !id.endsWith('.Primitives')),
    'Moderato.Domain', 'Moderato.Layer.Domain.Shared', 'Moderato.Layer.Domain', 'Moderato.Layer.Contracts',
  ].sort();
  const named = (file, start) => {
    const text = readFileSync(join(root, file), 'utf8');
    const from = text.indexOf(start);
    assert.ok(from >= 0, `${start} not found in ${file}`);
    const list = text.slice(from, text.indexOf(';', from));
    return [...list.matchAll(/"(Moderato\.[^"*]+)"/g)].map(([, name]) => name).sort();
  };
  test('BclOnlyReferences (MOD0503/MOD0504) names level 0 without .Primitives, Moderato.Domain and the bundles', () =>
    assert.deepEqual(named('src/dotnet/Tooling/Moderato.Analyzers/Architecture/BclOnlyReferences.cs', 'Names ='), expected));
  test('ModuleConventions names level 0 without .Primitives, Moderato.Domain and the bundles', () =>
    assert.deepEqual(named('src/dotnet/Tooling/Moderato.Testing.Architecture/ModuleConventions.References.cs', 'BclOnlyNames ='), expected));
});

describe('every package <Description> starts with its project layer (ADR-0042, #125)', () => {
  test('all packages', () => {
    const problems = packageIds(root).map((id) => {
      const text = readFileSync(join(root, packagePaths(id).project), 'utf8');
      return descriptionViolation(id, /<Description>([^<]*)<\/Description>/.exec(text)?.[1]);
    }).filter(Boolean);
    assert.deepEqual(problems, []);
  });
  test('a missing or layer-less description is a violation, a layer-first one is not', () => {
    assert.match(descriptionViolation('Moderato.Results', undefined), /no <Description>/);
    assert.match(descriptionViolation('Moderato.Results', 'Results for business operations.'), /must start with the project layer/);
    assert.equal(descriptionViolation('Moderato.Results', 'For Domain.Shared: results.'), undefined);
    assert.equal(descriptionViolation('Moderato.Sdk', 'Moderato build SDK.'), undefined);
  });
});
