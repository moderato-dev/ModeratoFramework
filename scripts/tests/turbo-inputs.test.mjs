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
