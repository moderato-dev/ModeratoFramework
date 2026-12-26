import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';

const root = 'claude/plugins';
const walk = (d) => readdirSync(d, { withFileTypes: true }).flatMap((e) =>
  e.isDirectory() ? walk(join(d, e.name)) : e.name.endsWith('.md') ? [join(d, e.name)] : []);

test('every code fence in plugin markdown is closed by a bare fence line', () => {
  for (const file of walk(root)) {
    let open = false;
    for (const line of readFileSync(file, 'utf8').split('\n')) {
      if (!open && /^```\S*\s*$/.test(line) || !open && /^```\w/.test(line)) open = true;
      else if (open && /^```/.test(line)) {
        assert.match(line, /^```\s*$/, `${file}: closing fence has trailing text`);
        open = false;
      }
    }
    assert.equal(open, false, `${file}: unclosed code fence`);
  }
});
