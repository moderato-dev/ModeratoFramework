// #206: apps carry no comments by default; XML docs only on the API contract (dotnet-backend platform.md, Comments).
// #394: packages carry short docs on their public API and nothing else (src/README.md, Comments).
import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { repoRoot } from '../lib/paths.mjs';
import { walk } from '../lib/walk.mjs';
import {
  commentStats, commentViolations, isGenerated, packageCommentViolations, scriptCommentViolations,
} from '../lib/comments.mjs';

const root = join(repoRoot(import.meta.url), '..');
const skip = ['bin', 'obj', 'artifacts', 'dist', 'node_modules', '.nuget-local-packages', 'storybook-static'];
const sources = (dir, extension = /\.cs$/) => walk(join(root, dir), { skip }).filter((file) => extension.test(file))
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

describe('packageCommentViolations', () => {
  const inClass = (doc, member, type = 'public class A') => packageCommentViolations('a.cs', `${type}\n{\n${doc}\n    ${member}\n}`);
  const nonPublic = ['a.cs:3 XML doc outside the public API'];
  const doc = '    /// <summary>A.</summary>';

  for (const member of ['public int B();', 'protected int B();', 'protected internal int B();', 'public static int B();', 'extension(int b)']) {
    test(`an XML doc on "${member}" is allowed`, () => assert.deepEqual(inClass(doc, member), []));
  }
  for (const member of ['internal int B();', 'private protected int B();', 'static int B();', 'private const int B = 1;']) {
    test(`an XML doc on "${member}" is a violation`, () => assert.deepEqual(inClass(doc, member), nonPublic));
  }
  test('a public member of an internal type is not public API', () =>
    assert.deepEqual(inClass(doc, 'public int B();', 'internal sealed class A'), nonPublic));
  test('a member of a public interface or enum is public API', () => {
    assert.deepEqual(inClass(doc, 'int B();', 'public interface IA'), []);
    assert.deepEqual(inClass(doc, 'B,', 'public enum A'), []);
  });
  test('an attribute between the doc and its declaration is read over', () =>
    assert.deepEqual(inClass(`${doc}\n    [X(\n        "a [",\n        1)]\n    [Y]`, 'public int B();'), []));
  test('an XML doc in a test project is a violation', () =>
    assert.deepEqual(packageCommentViolations('M.Tests/a.cs', '/// <summary>A.</summary>\npublic class A;'), ['M.Tests/a.cs:1 XML doc outside the public API']));
  test('an XML doc of six lines is a violation', () =>
    assert.deepEqual(inClass(Array(6).fill('    /// a').join('\n'), 'public int B();'), ['a.cs:3 XML doc of 6 lines (max 5)']));
  test('a comment of three lines is a violation', () =>
    assert.deepEqual(packageCommentViolations('a.cs', '// a\n// b\n// c'), ['a.cs:1 comment of 3 lines (max 2)']));
  for (const text of ['<see langword="false"/>when', '<c>src</c>and', '<c>name</c>(any)']) {
    test(`"${text}" misses a space after the tag`, () =>
      assert.deepEqual(packageCommentViolations('a.cs', `/// <summary>${text}.</summary>\npublic class A;`), ['a.cs:1 no space after an inline tag']));
  }
  test('a plural s or punctuation right after a tag is allowed', () =>
    assert.deepEqual(packageCommentViolations('a.cs', '/// <summary><see cref="A"/>s, <c>b</c>.</summary>\npublic class A;'), []));
  test('the params of a record document its members, so they do not count', () => {
    const params = Array(6).fill('    /// <param name="B">A.</param>').join('\n');
    assert.deepEqual(inClass(`${doc}\n${params}`, 'public sealed record C(int B);'), []);
    assert.deepEqual(inClass(`${doc}\n${params}`, 'public void C(int b);'), ['a.cs:3 XML doc of 7 lines (max 5)']);
  });
  test('source text a generator writes is not read as docs', () =>
    assert.deepEqual(packageCommentViolations('a.cs', 'var a = """\n    /// <summary>A.</summary>\n    // a\n    // b\n    // c\n    """;'), []));
});

describe('scriptCommentViolations', () => {
  test('TSDoc on an export and its members is allowed', () =>
    assert.deepEqual(scriptCommentViolations('a.ts', '/** A. */\n// eslint-disable-next-line x\nexport interface A {\n  /** B. */\n  format: string;\n}'), []));
  test('TSDoc on a declaration exported below is allowed', () =>
    assert.deepEqual(scriptCommentViolations('a.ts', '/** A. */\nfunction a() {}\nexport { a };'), []));
  test('TSDoc on anything else is a violation', () => {
    assert.deepEqual(scriptCommentViolations('a.ts', '/** A. */\nconst a = 1;'), ['a.ts:1 TSDoc outside the public API']);
    assert.deepEqual(scriptCommentViolations('a.ts', 'export function a() {\n  /** B. */\n  const b = 1;\n}'), ['a.ts:2 TSDoc outside the public API']);
  });
  test('TSDoc of six lines is a violation', () =>
    assert.deepEqual(scriptCommentViolations('a.ts', '/**\n * a\n * b\n * c\n * d\n */\nexport const a = 1;'), ['a.ts:1 TSDoc of 6 lines (max 5)']));
  test('the behaviour tags of a component contract document its behaviour, so they do not count', () => {
    const doc = `/**\n * a\n${' * @behaviour b\n'.repeat(6)} */\nexport interface A {}`;
    assert.deepEqual(scriptCommentViolations('src/A/A.contract.ts', doc), []);
    assert.deepEqual(scriptCommentViolations('a.ts', doc), ['a.ts:1 TSDoc of 9 lines (max 5)']);
  });
  test('a line over 120 characters counts as the lines it would take', () =>
    assert.deepEqual(scriptCommentViolations('a.ts', `// ${'a'.repeat(250)}`), ['a.ts:1 comment of 3 lines (max 2)']));
  test('any other comment of three lines is a violation', () => {
    assert.deepEqual(scriptCommentViolations('a.ts', '// a\n// b\n// c'), ['a.ts:1 comment of 3 lines (max 2)']);
    assert.deepEqual(scriptCommentViolations('a.tsx', '{/* a\n b\n c */}'), ['a.tsx:1 comment of 3 lines (max 2)']);
  });
});

for (const [dir, extension, violations] of [
  ['src/dotnet', /\.cs$/, packageCommentViolations],
  ['src/web', /\.tsx?$/, scriptCommentViolations],
]) {
  test(`${dir} follows the comments rule of packages`, () => {
    const files = sources(dir, extension);
    assert.ok(files.length > 100, `${dir}: files read`);
    assert.deepEqual(files.flatMap(([path, text]) => violations(path, text)), []);
  });
}
