import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { parseFrontmatter, markdownTitle, lineCount } from '../lib/frontmatter.mjs';

const doc = (eol) => ['---', 'name: demo', 'description: A demo skill', '---', '# Heading', 'body'].join(eol);

describe('parseFrontmatter', () => {
  for (const [label, eol] of [['LF', '\n'], ['CRLF', '\r\n']]) {
    test(`reads name and description from ${label} content`, () => {
      assert.deepEqual(parseFrontmatter(doc(eol)), { name: 'demo', description: 'A demo skill' });
    });
  }
  test('returns undefined fields when there is no frontmatter', () => {
    assert.deepEqual(parseFrontmatter('# Just a title'), { name: undefined, description: undefined });
  });
});

describe('markdownTitle', () => {
  test('returns the first level-1 heading without trailing CR', () => assert.equal(markdownTitle('x\r\n# Title here\r\ny', 'fb'), 'Title here'));
  test('falls back when there is no heading', () => assert.equal(markdownTitle('nothing', 'fb'), 'fb'));
});

describe('lineCount', () => {
  test('counts the same for LF and CRLF', () => assert.equal(lineCount('a\r\nb\r\nc'), lineCount('a\nb\nc')));
});
