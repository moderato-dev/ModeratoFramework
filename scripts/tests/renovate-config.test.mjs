import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { join, dirname } from 'node:path';

// Issues #103 and #80 / ADR-0037: the framework repo and every app run the same Renovate policy.
const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const load = (file) => JSON.parse(readFileSync(join(root, file), 'utf8'));
const configs = { framework: load('renovate.json'), 'app template': load('templates/app/renovate.json') };

for (const [name, config] of Object.entries(configs)) {
  describe(`renovate.json (${name})`, () => {
    const rules = config.packageRules ?? [];
    const onRelease = (rule) => (rule.matchBaseBranches ?? []).some((b) => b.startsWith('/^release'));

    test('covers the default branch and every release branch', () => {
      assert.deepEqual(config.baseBranchPatterns, ['$default', '/^release\\/.*/']);
    });
    test('updates in one weekly window', () => {
      assert.ok(config.schedule.some((s) => /week|monday/i.test(s)), 'weekly schedule expected');
    });
    test('holds a new release for 3 days', () => {
      assert.equal(config.minimumReleaseAge, '3 days');
    });
    test('opens vulnerability fixes immediately, ignoring schedule and release age', () => {
      const alerts = config.vulnerabilityAlerts;
      assert.ok(alerts, 'vulnerabilityAlerts missing');
      assert.ok(alerts.schedule === undefined || alerts.schedule.includes('at any time'));
      assert.ok([undefined, '0 days'].includes(alerts.minimumReleaseAge));
    });
    test('reads OSV for dependencies only a release branch has', () => {
      assert.equal(config.osvVulnerabilityAlerts, true);
    });
    test('allows only patches on release branches', () => {
      const patchOnly = rules.find((r) => onRelease(r) && r.enabled === false);
      assert.ok(patchOnly, 'rule disabling minor and major on release branches missing');
      assert.ok(patchOnly.matchUpdateTypes.includes('minor') && patchOnly.matchUpdateTypes.includes('major'));
      assert.ok(!patchOnly.matchUpdateTypes.includes('patch'));
    });
    test('automerges patches and devDependency minors on green CI', () => {
      const merge = rules.filter((r) => r.automerge === true);
      assert.ok(merge.some((r) => r.matchUpdateTypes?.includes('patch')), 'patch automerge missing');
      assert.ok(
        merge.some((r) => r.matchDepTypes?.includes('devDependencies') && r.matchUpdateTypes?.includes('minor')),
        'devDependency minor automerge missing',
      );
    });
  });
}

describe('renovate.json (app template)', () => {
  const rules = configs['app template'].packageRules;
  const group = rules.filter((r) => r.matchPackageNames?.some((p) => p.startsWith('Moderato') || p.includes('moderato-dev')));

  test('updates SDK, Moderato.*, @moderato-dev/* and the devcontainer tag in ONE entry', () => {
    assert.equal(group.length, 1);
    for (const n of ['Moderato.Sdk', 'Moderato.*', '@moderato-dev/*', 'ghcr.io/moderato-dev/moderato-devcontainer']) {
      assert.ok(group[0].matchPackageNames.includes(n), `${n} missing from the Moderato group`);
    }
    assert.ok(group[0].groupName);
  });
  test('does not automerge the Moderato group until the app records its risk analysis', () => {
    assert.equal(group[0].automerge, false);
  });
  test('keeps the app third-party dependencies out of the Moderato group', () => {
    const others = rules.filter((r) => r.groupName && !group.includes(r));
    assert.ok(others.length > 0, 'a separate group for third-party dependencies is missing');
  });
  test('stays platform neutral: GitHub and Azure DevOps', () => {
    assert.equal(configs['app template'].platform, undefined);
  });
});

describe('renovate.json (framework)', () => {
  test('groups per ecosystem: .NET, npm, Actions, container', () => {
    const groups = configs.framework.packageRules.map((r) => r.groupName).filter(Boolean);
    for (const g of ['dotnet', 'npm', 'github-actions', 'container']) assert.ok(groups.includes(g), `${g} group missing`);
  });
  test('pins GitHub Actions to a commit SHA', () => {
    assert.ok(configs.framework.extends.includes('helpers:pinGitHubActionDigests'));
  });
});
