#!/usr/bin/env node
// Adds a package skeleton: project + AssemblyMarker + PublicAPI.*.txt, test project, package doc, solution entries, Sdk.props version.
// Usage: node scripts/new-package.mjs <Name> [--analyzer | --meta] [--no-tests] [--ref <Name>[,<Name>]]...
//   --analyzer  netstandard2.0 Roslyn component (analyzer or source generator), packed under analyzers/
//   --meta      meta-package (Moderato.Layer.*): no code, no tests, only dependencies
//   --no-tests  no <Name>.Tests project
//   --ref       ProjectReference to another Moderato package (repeatable)
// The package lies in its group folder (Core, AspNetCore, Modules/<Family>, ...); a new family first gets a level and a group in scripts/lib/packages.mjs.
// Existing files are never overwritten.
import { readFileSync, writeFileSync, existsSync, mkdirSync } from 'node:fs';
import { join, dirname } from 'node:path';
import { repoRoot } from './lib/paths.mjs';
import { matchEol } from './lib/frontmatter.mjs';
import {
  parseNewPackageArgs, packagePaths, packageCsproj, testCsproj, assemblyMarker, packageDoc, tracksPublicApi, publicApiFile,
  solutionFolder, addProjectsToSlnx, addPackageVersion,
} from './lib/packages.mjs';

// MODERATO_REPO_ROOT: the tests run the script against a temporary copy, never the real repo.
const root = process.env.MODERATO_REPO_ROOT ?? repoRoot(import.meta.url);
let args, folder, paths;
// Refuses a package without a level (ADR-0042) or a group folder (ADR-0012), before anything is written.
try { args = parseNewPackageArgs(process.argv.slice(2)); folder = solutionFolder(args.id); paths = packagePaths(args.id); }
catch (e) { console.error(e.message); process.exit(1); }

const written = [];
const create = (rel, content) => {
  const path = join(root, rel);
  if (existsSync(path)) return;
  mkdirSync(dirname(path), { recursive: true });
  writeFileSync(path, content);
  written.push(rel);
};
const edit = (rel, transform) => {
  const path = join(root, rel);
  const before = readFileSync(path, 'utf8');
  const after = matchEol(transform(before), before);
  if (after !== before) { writeFileSync(path, after); written.push(rel); }
};

for (const ref of args.refs)
  if (!existsSync(join(root, packagePaths(ref).project))) { console.error(`Referenced package not found: ${ref}`); process.exit(1); }

create(paths.project, packageCsproj(args));
if (!args.meta) create(paths.marker, assemblyMarker(args.id));
if (tracksPublicApi(args)) for (const file of [paths.publicApiShipped, paths.publicApiUnshipped]) create(file, publicApiFile);
if (args.tests) create(paths.testProject, testCsproj(args));
create(paths.doc, packageDoc(readFileSync(join(root, 'claude/plugins/moderato-dotnet/skills/packages/references/_template.md'), 'utf8'), args.id));
edit('Moderato.slnx', (t) => addProjectsToSlnx(t, folder, [paths.project, ...(args.tests ? [paths.testProject] : [])]));
edit('src/dotnet/Tooling/Moderato.Sdk/Sdk/Sdk.props', (t) => addPackageVersion(t, args.id));

console.log(written.length ? `Written:\n- ${written.join('\n- ')}` : `${args.id}: nothing to do.`);
console.log('Next: add it to overview.md, dotnet build Moderato.slnx.');
