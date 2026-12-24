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
    assert.ok(JSON.parse(read(file.replace('turbo.json', 'src/e2e/areas.json'))).all.includes('languages.json'));
  });
}
