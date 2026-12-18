import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync, readdirSync, existsSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { join, dirname } from 'node:path';

// Issue #102 / ADR-0037: the app template ships a SHA-pinned, free security.yml plus its triage files.
const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const read = (file) => readFileSync(join(root, file), 'utf8');
const workflow = read('templates/app/.github/workflows/security.yml');
const usesLines = (text) => [...text.matchAll(/^\s*(?:-\s+)?uses:\s*(\S+)(.*)$/gm)].map((m) => ({ ref: m[1], rest: m[2] }));
const frameworkWorkflows = readdirSync(join(root, '.github/workflows')).map((f) => read(`.github/workflows/${f}`));
// A job block: from "  <name>:" at two-space indent to the next job.
const job = (name) => workflow.match(new RegExp(`^  ${name}:\\n(?:(?:    .*|)\\n)+`, 'm'))?.[0] ?? assert.fail(`job ${name} missing`);

describe('the template security workflow', () => {
  test('pins every action to a commit SHA with its version in a comment', () => {
    const remote = usesLines(workflow).filter((u) => !u.ref.startsWith('./'));
    assert.ok(remote.length > 0);
    for (const { ref, rest } of remote) {
      assert.match(ref, /^[\w.-]+\/[\w./-]+@[0-9a-f]{40}$/, ref);
      assert.match(rest, /#\s*v\d+\.\d+\.\d+/, `${ref} lacks a version comment`);
    }
  });
  test('uses the same SHA as the framework workflows for actions they share', () => {
    const shaOf = (ref) => ref.split('@');
    const framework = new Map(frameworkWorkflows.flatMap((t) => usesLines(t)).map((u) => shaOf(u.ref)));
    for (const { ref } of usesLines(workflow)) {
      const [name, sha] = shaOf(ref);
      if (framework.has(name)) assert.equal(sha, framework.get(name), name);
    }
  });
  test('never references trivy-action by tag (CVE-2026-33634)', () => {
    const trivy = usesLines(workflow).filter((u) => u.ref.startsWith('aquasecurity/trivy-action@'));
    assert.ok(trivy.length > 0);
    for (const { ref } of trivy) assert.match(ref, /@[0-9a-f]{40}$/);
  });
  test('defaults to read-only contents permission', () =>
    assert.match(workflow, /^permissions:\n  contents: read\n/m));
  test('runs on ready pull requests, on demand and from the release workflow', () => {
    assert.match(workflow, /pull_request:\s*\{\s*types:\s*\[opened, synchronize, reopened, ready_for_review\]\s*\}/);
    assert.match(workflow, /^  workflow_dispatch:/m);
    assert.match(workflow, /^  workflow_call:/m);
  });
  test('skips draft pull requests in every job', () => {
    for (const name of ['secrets', 'deps', 'iac', 'image', 'sast', 'dast'])
      assert.match(job(name), /github\.event\.pull_request\.draft != true/, name);
  });
  test('runs sast and dast only behind repository variables', () => {
    assert.match(job('sast'), /vars\.SECURITY_SAST == 'true'/);
    assert.match(job('dast'), /vars\.SECURITY_DAST_URL != ''/);
  });
  test('uploads SARIF to the Security tab only when the variable allows it, with security-events write only there', () => {
    assert.match(workflow, /vars\.SECURITY_SARIF_UPLOAD == 'true'/);
    assert.match(job('sarif'), /if: .*vars\.SECURITY_SARIF_UPLOAD == 'true'/);
    assert.match(job('sarif'), /security-events: write/);
    assert.equal(workflow.match(/security-events: write/g).length, 1);
    assert.match(job('sarif'), /github\/codeql-action\/upload-sarif@[0-9a-f]{40}/);
  });
  test('skips PSRule when the repository has no Bicep', () => {
    const iac = job('iac');
    assert.match(iac, /\*\.bicep/);
    assert.match(iac, /steps\.detect\.outputs\.bicep == 'true'/);
    assert.match(iac, /skipped: no Bicep/);
  });
  test('fails on HIGH and CRITICAL findings', () => {
    assert.match(workflow, /severity:\s*'HIGH,CRITICAL'/);
    assert.match(workflow, /exit-code:\s*'?1'?/);
  });
  test('limits SARIF output to the severity on every Trivy step (else exit-code fails on LOW/MEDIUM)', () => {
    const steps = workflow.split(/^\s*- (?=uses:)/m).filter((s) => s.startsWith('uses: aquasecurity/trivy-action@'));
    assert.equal(steps.length, 3);
    for (const s of steps) assert.match(s, /limit-severities-for-sarif:\s*true/);
  });
  test('uploads each Trivy SARIF file with its own category, skipping a missing file', () => {
    const upload = job('sarif');
    for (const c of ['trivy-fs', 'trivy-config', 'trivy-image']) {
      assert.match(upload, new RegExp(`category: ${c}\\b`), c);
      assert.match(upload, new RegExp(`hashFiles\\('sarif/${c}/${c}\\.sarif'\\) != ''`), c);
    }
    assert.equal(upload.match(/upload-sarif@/g).length, 3);
  });
  test('passes the detected Dockerfile through env, not an expression inside run', () => {
    assert.doesNotMatch(workflow, /run:.*\$\{\{ steps\./);
    assert.match(job('image'), /DOCKERFILE: \$\{\{ steps\.detect\.outputs\.dockerfile \}\}/);
  });
  test('writes a findings summary per scanner job', () => {
    for (const name of ['secrets', 'deps', 'iac', 'image', 'sast'])
      assert.match(job(name), /GITHUB_STEP_SUMMARY/, name);
  });
  test('downloads the gitleaks CLI with a pinned version and a sha256 check', () => {
    const secrets = job('secrets');
    assert.match(secrets, /GITLEAKS_VERSION: \d+\.\d+\.\d+/);
    assert.match(secrets, /GITLEAKS_SHA256: [0-9a-f]{64}/);
    assert.match(secrets, /sha256sum --check/);
  });
  test('pins the Semgrep image by digest', () =>
    assert.match(job('sast'), /semgrep\/semgrep:\d+\.\d+\.\d+@sha256:[0-9a-f]{64}/));
});

describe('the template triage files', () => {
  test('.trivyignore explains that every entry needs a reason and an expiry', () => {
    const text = read('templates/app/.trivyignore');
    assert.match(text, /reason/i);
    assert.match(text, /expir/i);
  });
  for (const file of ['.gitleaksignore', 'ps-rule.yaml'])
    test(`${file} ships with the template`, () => assert.ok(existsSync(join(root, 'templates/app', file))));
});

describe('the template Renovate config', () => {
  const config = JSON.parse(read('templates/app/renovate.json'));
  test('pins GitHub Actions to digests', () => assert.ok(config.extends.includes('helpers:pinGitHubActionDigests')));
  test('groups github-actions updates in one pull request', () =>
    assert.ok(config.packageRules.some((r) => r.matchManagers?.includes('github-actions') && r.groupName)));
  test('updates the pinned tool versions in security.yml from their release comments', () => {
    const manager = config.customManagers.find((m) => m.managerFilePatterns.some((p) => p.includes('security')));
    assert.ok(manager);
    assert.equal(manager.customType, 'regex');
    assert.equal(manager.extractVersionTemplate, '^v?(?<version>.+)$');
    assert.match(workflow, /# renovate: datasource=github-releases depName=gitleaks\/gitleaks/);
  });
});
