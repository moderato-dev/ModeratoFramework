import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { extractRegions, renderSnippet, injectSnippets, projectLabel } from '../lib/snippets.mjs';

const lines = (...l) => l.join('\n');

describe('extractRegions', () => {
  test('finds a named region between its start and end markers', () => {
    const { regions, errors } = extractRegions(lines('using X;', '// <snippet:open>', 'class A {}', '// </snippet:open>', 'tail'));
    assert.deepEqual(errors, []);
    assert.deepEqual(regions.get('open').lines, ['class A {}']);
  });
  test('accepts indented markers and XML comment markers', () => {
    const { regions } = extractRegions(lines('  <!-- <snippet:refs> -->', '  <A />', '  <!-- </snippet:refs> -->'));
    assert.deepEqual(regions.get('refs').lines, ['  <A />']);
  });
  test('keeps the markers of a nested region inside the outer one', () => {
    const { regions } = extractRegions(lines('// <snippet:outer>', 'a', '// <snippet:inner>', 'b', '// </snippet:inner>', '// </snippet:outer>'));
    assert.deepEqual(regions.get('inner').lines, ['b']);
    assert.deepEqual(regions.get('outer').lines, ['a', '// <snippet:inner>', 'b', '// </snippet:inner>']);
  });
  test('reads the flags after the region name', () => {
    const { regions } = extractRegions(lines('// <snippet:a keep-docs>', 'x', '// </snippet:a>'));
    assert.deepEqual([...regions.get('a').flags], ['keep-docs']);
  });
  test('reports a region that is never closed', () => {
    assert.deepEqual(extractRegions(lines('// <snippet:open>', 'a')).errors, ['region open is not closed']);
  });
  test('reports an end marker without a start', () => {
    assert.deepEqual(extractRegions('// </snippet:open>').errors, ['region open ends without a start']);
  });
  test('reports a region name used twice in one file', () => {
    const text = lines('// <snippet:a>', '// </snippet:a>', '// <snippet:a>', '// </snippet:a>');
    assert.deepEqual(extractRegions(text).errors, ['region a is defined twice']);
  });
  test('reads CRLF files like LF files', () => {
    assert.deepEqual(extractRegions('// <snippet:a>\r\nx\r\n// </snippet:a>\r\n').regions.get('a').lines, ['x']);
  });
});

describe('renderSnippet', () => {
  test('dedents the region and puts the file label on top as a comment', () => {
    assert.equal(renderSnippet(['    class A', '    {', '    }'], 'P/A.cs'), lines('// P/A.cs', 'class A', '{', '}'));
  });
  test('joins a leading line comment onto the label', () => {
    assert.equal(renderSnippet(['  // one place, no literals', '  class A {}'], 'P/A.cs'), lines('// P/A.cs — one place, no literals', 'class A {}'));
  });
  test('drops XML doc comments: the code is the example', () => {
    assert.equal(renderSnippet(['/// <summary>A</summary>', 'class A {}'], 'P/A.cs'), lines('// P/A.cs', 'class A {}'));
  });
  test('one-line members that lose their XML docs lose the blank line between them too', () => {
    const region = ['enum E', '{', '    /// <summary>A</summary>', '    A,', '', '    /// <summary>B</summary>', '    B,', '}', '', '/// <summary>C</summary>', 'class C {}'];
    assert.equal(renderSnippet(region, 'f.cs'), lines('// f.cs', 'enum E', '{', '    A,', '    B,', '}', '', 'class C {}'));
  });
  test('joins a leading comment wrapped over several lines onto the label as one line', () => {
    assert.equal(
      renderSnippet(['  // one place,', '  // no literals', '  class A {}'], 'P/A.cs'),
      lines('// P/A.cs — one place, no literals', 'class A {}'),
    );
  });

  test('keeps XML doc comments with keep-docs, without joining them onto the label', () => {
    const region = ['/// <summary>A</summary>', 'class A {}'];
    assert.equal(renderSnippet(region, 'P/A.cs', new Set(['keep-docs'])), lines('// P/A.cs', '/// <summary>A</summary>', 'class A {}'));
  });
  test('uses an XML comment for the label of project files', () => {
    assert.equal(renderSnippet(['<A />'], 'P/P.csproj'), lines('<!-- P/P.csproj -->', '<A />'));
  });
  test('drops the markers of nested regions', () => {
    assert.equal(renderSnippet(['a', '// <snippet:inner>', 'b', '// </snippet:inner>'], 'f.cs'), lines('// f.cs', 'a', 'b'));
  });
  test('replaces a hidden part by one ellipsis line that keeps the text after the marker', () => {
    const region = ['f(', '    // <snippet-hide> other fields', '    x,', '    y,', '    // </snippet-hide>', ');'];
    assert.equal(renderSnippet(region, 'f.cs'), lines('// f.cs', 'f(', '    // … other fields', ');'));
  });
  test('a hidden part named after a region hides only in that region', () => {
    const region = ['a', '// <snippet-hide:outer> rest', 'b', '// </snippet-hide:outer>'];
    assert.equal(renderSnippet(region, 'f.cs', new Set(), 'outer'), lines('// f.cs', 'a', '// … rest'));
    assert.equal(renderSnippet(region, 'f.cs', new Set(), 'inner'), lines('// f.cs', 'a', 'b'));
  });
  test('trims blank lines around the region', () => {
    assert.equal(renderSnippet(['', 'a', ''], 'f.cs'), lines('// f.cs', 'a'));
  });
  test('ignores blank lines when dedenting and keeps them empty', () => {
    assert.equal(renderSnippet(['    a', '', '    b'], 'f.cs'), lines('// f.cs', 'a', '', 'b'));
  });
});

describe('injectSnippets', () => {
  const snippets = new Map([['a', 'A1\nA2'], ['b', 'B']]);
  const render = (name) => snippets.get(name);

  test('replaces the fenced block after a snippet comment with the snippet', () => {
    const md = lines('Text', '<!-- snippet: a -->', '```csharp', 'old', '```', 'after');
    const { text, used, missing } = injectSnippets(md, render);
    assert.equal(text, lines('Text', '<!-- snippet: a -->', '```csharp', 'A1', 'A2', '```', 'after'));
    assert.deepEqual([...used], ['a']);
    assert.deepEqual(missing, []);
  });
  test('joins several snippets in one block with a blank line', () => {
    const md = lines('<!-- snippet: a b -->', '```csharp', '```');
    assert.equal(injectSnippets(md, render).text, lines('<!-- snippet: a b -->', '```csharp', 'A1', 'A2', '', 'B', '```'));
  });
  test('reports a snippet name that no region defines and leaves the block alone', () => {
    const md = lines('<!-- snippet: nope -->', '```csharp', 'old', '```');
    const { text, missing } = injectSnippets(md, render);
    assert.equal(text, md);
    assert.deepEqual(missing, ['nope']);
  });
  test('leaves blocks without a snippet comment alone', () => {
    const md = lines('```csharp', 'hand written', '```');
    assert.equal(injectSnippets(md, render).text, md);
  });
  test('keeps CRLF line endings', () => {
    const md = '<!-- snippet: b -->\r\n```csharp\r\nold\r\n```\r\n';
    assert.equal(injectSnippets(md, render).text, '<!-- snippet: b -->\r\n```csharp\r\nB\r\n```\r\n');
  });
});

describe('projectLabel', () => {
  test('is the path from the folder holding the project folder', () => {
    const projects = new Set(['tests/Banking/src/Banking/Banking.Domain', 'tests/Banking/src/Banking/Banking.Domain.Tests']);
    assert.equal(projectLabel('tests/Banking/src/Banking/Banking.Domain/Accounts/Account.cs', projects), 'Banking.Domain/Accounts/Account.cs');
    assert.equal(projectLabel('tests/Banking/src/Banking/Banking.Domain.Tests/StoredCustomers.cs', projects), 'Banking.Domain.Tests/StoredCustomers.cs');
  });
  test('is the file name when no project folder holds the file', () => {
    assert.equal(projectLabel('tests/Banking/Directory.Build.props', new Set()), 'Directory.Build.props');
  });
});
