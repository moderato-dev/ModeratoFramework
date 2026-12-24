import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { join, dirname } from 'node:path';

// Issues #103 and #80 / ADR-0037: the framework repo and every app run the same Renovate policy.
const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const load = (file) => JSON.parse(readFileSync(join(root, file), 'utf8'));
const configs = { framework: load('renovate.json'), 'app template': load('templates/app/renovate.json') };
// ADR-0038: the framework patches release/*; ADR-0046: an app patches hotfix/YYYY.N.
const patchBranches = { framework: '/^release\\/.*/', 'app template': '/^hotfix\\/.*/' };

for (const [name, config] of Object.entries(configs)) {
  describe(`renovate.json (${name})`, () => {
    const rules = config.packageRules ?? [];
    const onPatchBranch = (rule) => (rule.matchBaseBranches ?? []).some((b) => b === patchBranches[name]);

    test('covers the default branch and every branch that patches a live version', () => {
      assert.deepEqual(config.baseBranchPatterns, ['$default', patchBranches[name]]);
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
    test('reads OSV for dependencies only a patch branch has', () => {
      assert.equal(config.osvVulnerabilityAlerts, true);
    });
    test('allows only patches on patch branches', () => {
      const patchOnly = rules.find((r) => onPatchBranch(r) && r.enabled === false);
      assert.ok(patchOnly, 'rule disabling minor and major on patch branches missing');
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
  const group = rules.filter((r) => r.matchPackageNames?.includes('Moderato.Sdk') && !r.matchPackageNames.some((p) => p.startsWith('!')));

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
  test('leaves the sample and the templates to their own configs', () => {
    const ignore = configs.framework.ignorePaths;
    assert.ok(ignore.includes('samples/**') && ignore.includes('templates/**'));
  });
  test('keeps the default ignored folders that ignorePaths would replace', () => {
    assert.ok(configs.framework.ignorePaths.includes('**/node_modules/**'));
  });
});

for (const [name, config] of Object.entries(configs)) {
  describe(`renovate.json rule order and automerge scope (${name})`, () => {
    const rules = config.packageRules;
    test('has no automerge at the top level or in vulnerabilityAlerts: the patch rule decides', () => {
      assert.equal(config.automerge, undefined);
      assert.equal(config.vulnerabilityAlerts.automerge, undefined);
    });
    test('puts the patch-only rule of patch branches last', () => {
      assert.equal(rules.at(-1).enabled, false);
    });
  });
}

describe('renovate.json (app template) rule order and private feeds', () => {
  const config = configs['app template'];
  const rules = config.packageRules;
  const moderato = rules.find((r) => r.matchPackageNames?.includes('Moderato.Sdk'));

  test('puts the Moderato rule after every other automerge and groupName rule', () => {
    const lastOther = rules.map((r, i) => (r !== moderato && (r.automerge !== undefined || r.groupName !== undefined) ? i : -1));
    assert.ok(rules.indexOf(moderato) > Math.max(...lastOther));
  });
  test('takes Moderato packages without a release-age hold: they are our own lockstep packages', () => {
    assert.equal(moderato.minimumReleaseAge, '0 days');
  });
  test('reads GitHub Packages (NuGet, npm) and ghcr.io with the MODERATO_PACKAGES_TOKEN secret', () => {
    for (const host of ['nuget.pkg.github.com', 'npm.pkg.github.com', 'ghcr.io']) {
      const rule = config.hostRules.find((h) => h.matchHost === host);
      assert.ok(rule, `${host} hostRule missing`);
      assert.match(JSON.stringify(rule), /\{\{ secrets\.MODERATO_PACKAGES_TOKEN \}\}/);
    }
  });
  test('excludes Moderato packages from every third-party group', () => {
    const groups = rules.filter((r) => /third-party/.test(r.groupName ?? ''));
    assert.equal(groups.length, 3);
    for (const g of groups) assert.ok(g.matchPackageNames.some((n) => n.startsWith('!') && /oderato/.test(n)));
  });
});
