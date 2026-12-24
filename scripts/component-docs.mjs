#!/usr/bin/env node
// Makes the pages about the UI components from their contracts and stories (#339, ADR-0060): the contract is the spec.
// Checks first that every component, prop, event and type has its text and tags. Usage: node scripts/component-docs.mjs [--check]
import { existsSync, mkdirSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { repoRoot } from './lib/paths.mjs';
import { walk } from './lib/walk.mjs';
import { sameIgnoringEol } from './lib/frontmatter.mjs';
import {
  describeComponent, examples, parseContract, renderCatalogue, renderData, renderDocsStories, renderPage, textProblems, unknownBases,
} from './lib/component-docs.mjs';

// MODERATO_REPO_ROOT: the tests run the script against a temporary copy, never the real repo.
const root = process.env.MODERATO_REPO_ROOT ?? repoRoot(import.meta.url);
const check = process.argv.includes('--check');
const read = (file) => (existsSync(join(root, file)) ? readFileSync(join(root, file), 'utf8') : '');

const packagesDir = 'src/web/packages';
const basePackage = '@moderato-dev/ui-contracts';
const references = 'claude/plugins/moderato-react/skills/react-frontend/references';

const contractPackages = readdirSync(join(root, packagesDir))
  .map((name) => ({ dir: `${packagesDir}/${name}`, manifest: JSON.parse(read(`${packagesDir}/${name}/package.json`) || '{}') }))
  .filter(({ manifest }) => manifest.moderato?.uiContracts)
  .map(({ dir, manifest }) => ({
    dir,
    name: manifest.name,
    components: [...read(`${dir}/src/components.ts`).matchAll(/^export const (\w+)/gm)].map(([, component]) => component),
  }));

const problems = [];
const types = new Map();
const contractFile = /(?:\.contract|^base)\.ts$/;
for (const { dir } of contractPackages) {
  for (const file of walk(join(root, dir, 'src')).filter((f) => contractFile.test(f)).map((f) => `${dir}/src/${f}`)) {
    const contract = parseContract(file, read(file));
    problems.push(...contract.problems);
    for (const type of contract.types) types.set(type.name, type);
  }
}

const componentTypes = new Set(contractPackages.flatMap(({ components }) => components.map((name) => `${name}Props`)));
for (const type of types.values()) problems.push(...textProblems(type, componentTypes.has(type.name)), ...unknownBases(type, types));

const storiesOf = (name) => read(`${dirname(types.get(`${name}Props`).file)}/${name}.stories.tsx`);
for (const { dir, components } of contractPackages)
  for (const name of components) {
    if (!types.has(`${name}Props`)) problems.push(`${dir}: ${name} has no contract (${name}Props in ${name}.contract.ts)`);
    else if (examples(name, storiesOf(name)).length === 0) problems.push(`${dir}: ${name} has no story that shows <${name}> (${name}.stories.tsx)`);
  }

if (problems.length) fail(problems);

const components = contractPackages.flatMap(({ dir, name: packageName, components: names }) => names.map((name) =>
  ({ dir, ...describeComponent({ name, packageName, contract: types.get(`${name}Props`), types, stories: storiesOf(name) }) })));
const base = contractPackages.find(({ name }) => name === basePackage);
const baseComponents = components.filter(({ dir }) => dir === base.dir);
const outputs = new Map([
  [`${references}/components.md`, renderCatalogue(components)],
  ...components.map((component) => [`${references}/components/${component.name}.md`, renderPage(component)]),
  [`${base.dir}/src/component-docs.gen.ts`, renderData(baseComponents)],
  [`${base.dir}/src/Docs.gen.stories.tsx`, renderDocsStories(baseComponents)],
]);

const pagesDir = join(root, references, 'components');
const gone = (existsSync(pagesDir) ? readdirSync(pagesDir) : []).map((file) => `${references}/components/${file}`).filter((file) => !outputs.has(file));
const outdated = [...outputs].filter(([file, text]) => !sameIgnoringEol(read(file), text)).map(([file]) => file);

if (check) {
  if (outdated.length + gone.length) fail([...outdated, ...gone].map((file) => `${file} is out of date. Run: node scripts/component-docs.mjs`));
} else {
  for (const file of gone) rmSync(join(root, file));
  for (const file of outdated) {
    mkdirSync(dirname(join(root, file)), { recursive: true });
    writeFileSync(join(root, file), outputs.get(file));
  }
}
console.log(check || !outdated.length ? `Component docs up to date (${components.length}).` : `Component docs written: ${outdated.length} files.`);

function fail(messages) {
  console.error(`Component docs:\n- ${messages.join('\n- ')}`);
  process.exit(1);
}
