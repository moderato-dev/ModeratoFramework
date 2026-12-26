import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';

// A package build checks its generated API client against ../../../<App>.Host/openapi/*.json (turbo root: $TURBO_ROOT$/src/*.Host/openapi/*.json) (ADR-0048): when that
// document changes, turbo must not replay a cached green build (#180).
for (const file of ['templates/app/turbo.json', 'samples/Ticketing/turbo.json']) {
  test(`${file}: the build task re-runs when the host OpenAPI document changes`, () => {
    const { tasks } = JSON.parse(readFileSync(new URL(`../../${file}`, import.meta.url), 'utf8'));
    assert.ok(tasks.build.inputs.includes('$TURBO_DEFAULT$'), 'keeps the package files as inputs');
    assert.ok(tasks.build.inputs.includes('$TURBO_ROOT$/src/*.Host/openapi/*.json'), 'adds the host document');
  });
}

// Turbo hides an undeclared variable from the scripts it starts; the nested pnpm reads .npmrc again and warns about the token (#205).
for (const file of ['templates/app/turbo.json', 'samples/Ticketing/turbo.json']) {
  test(`${file}: turbo passes every variable of the app's .npmrc on to the package scripts`, () => {
    const read = (path) => readFileSync(new URL(`../../${path}`, import.meta.url), 'utf8');
    const variables = [...read('templates/app/.npmrc').matchAll(/\$\{(\w+)\}/g)].map(([, name]) => name);
    assert.ok(variables.length > 0, '.npmrc reads the feed token from a variable');
    assert.deepEqual(variables.filter((name) => !JSON.parse(read(file)).globalPassThroughEnv?.includes(name)), []);
  });
}

for (const file of ['templates/app/turbo.json', 'samples/Ticketing/turbo.json']) {
  test(`${file}: another app language rebuilds the frontend and runs every end-to-end area`, () => {
    const read = (path) => readFileSync(new URL(`../../${path}`, import.meta.url), 'utf8');
    assert.ok(JSON.parse(read(file)).globalDependencies?.includes('languages.json'));
    assert.ok(JSON.parse(read(file.replace('turbo.json', 'src/web/e2e/areas.json'))).all.includes('languages.json'));
  });
}

// A package build compares its generated files (messages.gen.ts, api/generated, ui.gen.ts) with their source; a build that only runs before
// packing finds an old file too late (#482).
for (const file of ['turbo.json', 'templates/app/turbo.json', 'samples/Ticketing/turbo.json']) {
  test(`${file}: lint builds the package itself, so an out-of-date generated file fails there`, () => {
    const { tasks } = JSON.parse(readFileSync(new URL(`../../${file}`, import.meta.url), 'utf8'));
    assert.deepEqual(tasks.lint.dependsOn, ['build']);
  });
}

// Prettier reads .prettierignore only from the folder it runs in; its options apply from every folder (#482).
for (const file of ['package.json', 'templates/app/package.json', 'samples/Ticketing/package.json']) {
  test(`${file}: prettier leaves generated files to their generator, from every folder`, () => {
    const text = readFileSync(new URL(`../../${file}`, import.meta.url), 'utf8');
    const { prettier } = JSON.parse(text.replace(/^\/\/#.*$/gm, ''));
    assert.deepEqual(prettier.overrides, [
      { files: ['**/*.gen.ts', '**/generated/**'], options: { requirePragma: true } },
    ]);
  });
}

// A repacked local package keeps its version: only the lock file shows that it changed (#482).
for (const file of ['templates/app/turbo.json', 'samples/Ticketing/turbo.json']) {
  test(`${file}: a new pack of a Moderato package rebuilds the frontend`, () => {
    const { globalDependencies } = JSON.parse(readFileSync(new URL(`../../${file}`, import.meta.url), 'utf8'));
    assert.ok(globalDependencies.includes('pnpm-lock.yaml'));
  });
}
