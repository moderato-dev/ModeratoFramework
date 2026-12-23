import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { isPackInput, packInputsHash, packIsCurrent } from '../lib/pack-inputs.mjs';

describe('isPackInput', () => {
  test('package sources, templates and the shared build files are inputs', () => {
    for (const f of ['src/dotnet/Moderato.Domain/Entity.cs', 'src/dotnet/Modules/Audit/Moderato.Modules.Audit/AuditModule.cs', 'templates/module/src/ModeratoModule/ModeratoModule.Domain.Tests/ModeratoModule.Domain.Tests.csproj', 'src/web/packages/ui/src/index.ts', 'templates/app/README.md', 'Directory.Packages.props', 'version.json', 'global.json', 'pnpm-lock.yaml']) {
      assert.equal(isPackInput(f), true, f);
    }
  });
  test('the package references are inputs: they are the packed package READMEs', () => {
    assert.equal(isPackInput('claude/plugins/moderato-dotnet/skills/packages/references/Moderato.Results.md'), true);
  });
  test('docs, skills, samples, tests, scripts and CI are not inputs', () => {
    for (const f of ['docs/MAINTAINING.md', 'claude/plugins/x/SKILL.md', 'samples/Ticketing/a.cs', 'tests/Banking/a.cs', 'src/dotnet/Modules/Audit/Moderato.Modules.Audit.Tests/a.cs', 'scripts/template-smoke.mjs', '.github/workflows/ci.yml', 'src/devcontainer/Dockerfile', 'README.md', 'llms.txt']) {
      assert.equal(isPackInput(f), false, f);
    }
  });
});

describe('packInputsHash', () => {
  const files = { 'b.cs': 'two', 'a.cs': 'one' };
  const read = (f) => files[f];
  test('does not depend on the order of the files', () => {
    assert.equal(packInputsHash(['a.cs', 'b.cs'], read), packInputsHash(['b.cs', 'a.cs'], read));
  });
  test('changes when a file changes', () => {
    assert.notEqual(packInputsHash(['a.cs', 'b.cs'], read), packInputsHash(['a.cs', 'b.cs'], (f) => (f === 'a.cs' ? 'changed' : files[f])));
  });
  test('changes when a file is renamed or removed', () => {
    const before = packInputsHash(['a.cs', 'b.cs'], read);
    assert.notEqual(before, packInputsHash(['a.cs', 'c.cs'], (f) => (f === 'c.cs' ? 'two' : files[f])));
    assert.notEqual(before, packInputsHash(['a.cs'], read));
  });
  test('a missing file (deleted, not yet staged) counts as a change, not an error', () => {
    assert.notEqual(packInputsHash(['a.cs', 'gone.cs'], (f) => { if (f === 'gone.cs') throw Object.assign(new Error('ENOENT'), { code: 'ENOENT' }); return files[f]; }), packInputsHash(['a.cs'], read));
  });
});

describe('packIsCurrent', () => {
  test('the stamp of the last pack matches the inputs', () => assert.equal(packIsCurrent('abc\n', 'abc'), true));
  test('another stamp or no stamp means repack', () => {
    assert.equal(packIsCurrent('abd', 'abc'), false);
    assert.equal(packIsCurrent(undefined, 'abc'), false);
  });
});
