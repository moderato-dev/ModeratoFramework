import { test } from 'node:test';
import assert from 'node:assert/strict';
import { existsSync, readFileSync } from 'node:fs';

const read = (path) => readFileSync(new URL(`../../${path}`, import.meta.url), 'utf8');

// browserslist refuses a list in both places (ADR-0052).
for (const web of ['templates/app/src/web/app', 'samples/Ticketing/src/web/app']) {
  test(`${web}: the supported browsers are one commented list in .browserslistrc, not in package.json`, () => {
    assert.ok(existsSync(new URL(`../../${web}/.browserslistrc`, import.meta.url)), '.browserslistrc exists');
    const lines = read(`${web}/.browserslistrc`).trim().split('\n');
    assert.ok(lines.some((line) => line.startsWith('#')), 'a comment says what the list decides');
    assert.deepEqual(lines.filter((line) => !line.startsWith('#')), ['baseline widely available']);
    assert.equal(JSON.parse(read(`${web}/package.json`).replace(/^\/\/#.*$/gm, '')).browserslist, undefined);
  });
}
