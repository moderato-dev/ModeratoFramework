import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { walk } from '../lib/walk.mjs';

const root = join(import.meta.dirname, '..', '..');
const skip = ['bin', 'obj', 'node_modules', 'artifacts', '.nuget-local-packages'];
const magic = [
  { rule: 'a configuration section by name: an options Section constant', pattern: /GetSection\(\s*\$?"/ },
  { rule: 'a configuration key as a literal: ConfigurationPath.Combine(XOptions.Section, nameof(...))', pattern: /"(?:--)?[A-Z][A-Za-z0-9]*:[A-Z{]|\}:[A-Z]/, unless: /const string Section(?:Name)? = |SuppressMessage\(/ },
  { rule: 'options without validation at start: AddOptions<X>().BindConfiguration(X.Section).ValidateOnStart()', pattern: /\.Configure<\w+>\(.*GetSection\(/ },
  { rule: 'a connection string by name: a ConnectionStringName constant', pattern: /(?:ConnectionString|SessionStore|UseHangfire)\(\s*\$?"|fallbackName:\s*"|'Default'/ },
];

test('templates, the Ticketing sample and the Banking snippets read their settings through options and constants, not magic strings (#209)', () => {
  const found = [];
  for (const folder of ['templates', 'samples/Ticketing', 'tests/Banking']) {
    for (const file of walk(join(root, folder), { skip }).filter((path) => path.endsWith('.cs'))) {
      readFileSync(join(root, folder, file), 'utf8').split('\n').forEach((line, index) => {
        for (const { rule, pattern, unless } of magic) if (pattern.test(line) && !unless?.test(line)) found.push(`${folder}/${file}:${index + 1} ${rule}`);
      });
    }
  }
  assert.deepEqual(found, []);
});
