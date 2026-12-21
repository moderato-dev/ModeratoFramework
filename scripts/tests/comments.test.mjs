// #206: apps carry no comments by default; XML docs only on the API contract (dotnet-backend platform.md, Comments).
import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { repoRoot } from '../lib/paths.mjs';
import { walk } from '../lib/walk.mjs';
import { commentViolations, commentStats, isGenerated } from '../lib/comments.mjs';

const root = join(repoRoot(import.meta.url), '..');
const skip = ['bin', 'obj', 'artifacts', 'node_modules', '.nuget-local-packages'];
const sources = (dir) => walk(join(root, dir), { skip }).filter((file) => file.endsWith('.cs'))
  .map((file) => [`${dir}/${file}`, readFileSync(join(root, dir, file), 'utf8')]);

describe('commentViolations', () => {
  test('an XML doc on a contract is allowed', () =>
    assert.deepEqual(commentViolations('src/M/M.Application.Contracts/A/R.cs', '/// <summary>A.</summary>\nrecord R;'), []));
  test('an XML doc on a Domain.Shared enum is allowed', () =>
    assert.deepEqual(commentViolations('src/M/M.Domain.Shared/A/S.cs', '/// <summary>A.</summary>\npublic enum S { A }'), []));
  test('an XML doc elsewhere is a violation', () =>
    assert.deepEqual(commentViolations('src/M/M.Domain/A/A.cs', 'x\n/// <summary>A.</summary>\nclass A;'), ['src/M/M.Domain/A/A.cs:2 XML doc outside the API contract']));
  test('a comment of three lines is a violation', () =>
    assert.deepEqual(commentViolations('a.cs', 'x\n// a\n// b\n// c\ny'), ['a.cs:2 comment of 3 lines (max 2)']));
  test('template directives split comments', () =>
    assert.deepEqual(commentViolations('a.cs', '// a\n// b\n//#if (x)\n// c'), []));
  test('snippet markers split comments', () =>
    assert.deepEqual(commentViolations('a.cs', '// <snippet:x>\n// a\n// b\n// </snippet:x>'), []));
  test('generated code is not checked', () =>
    assert.deepEqual(commentViolations('a.g.cs', '/// <summary>A.</summary>\n// a\n// b\n// c'), []));
});

test('commentStats counts full-line comments over non-blank lines', () =>
  assert.deepEqual(commentStats('// a\n\nx; // b\n//#if (y)\n'), { comments: 1, lines: 3 }));

for (const dir of ['templates', 'tests/Banking', 'samples/Ticketing']) {
  test(`${dir} follows the comments rule`, () => {
    const files = sources(dir);
    assert.ok(files.length > 10, `${dir}: C# files read`);
    assert.deepEqual(files.flatMap(([path, text]) => commentViolations(path, text)), []);
  });
}

test('under 5% of the hand-written C# lines of Ticketing are comments', () => {
  const total = sources('samples/Ticketing').filter(([path, text]) => !isGenerated(path, text))
    .map(([, text]) => commentStats(text))
    .reduce((sum, s) => ({ comments: sum.comments + s.comments, lines: sum.lines + s.lines }), { comments: 0, lines: 0 });
  const share = total.comments / total.lines;
  assert.ok(share < 0.05, `${total.comments} / ${total.lines} = ${(share * 100).toFixed(1)}%`);
});
