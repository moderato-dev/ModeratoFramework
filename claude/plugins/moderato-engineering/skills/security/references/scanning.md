# Security scanning

Decision: ADR-0037. One responsibility, one tool: never two scanners on one repo (every finding would be triaged twice).

## Default: `.github/workflows/security.yml` (app template, free)
|Job|Tool|Triage file|
|-|-|-|
|secrets|gitleaks|`.gitleaksignore`|
|deps|Trivy `fs` (lock files)|`.trivyignore`|
|iac|PSRule for Azure (only with `infra/**/*.bicep`), Trivy `config`|`ps-rule.yaml`, `.trivyignore`|
|image|Trivy `image` (skips without an app Dockerfile)|`.trivyignore`|
|sast (optional)|Semgrep CE, repo variable `SECURITY_SAST=true`|`.semgrepignore`|
|dast (optional)|ZAP baseline, repo variable `SECURITY_DAST_URL`|`.zap/rules.tsv`|

- Fails on HIGH/CRITICAL (dependencies and images: only with a fix). Runs on ready PRs, on demand and via `workflow_call` from the release workflow; no schedule.
- SARIF is a workflow artifact; set `SECURITY_SARIF_UPLOAD=true` for the Security tab (public repo or GitHub Code Security only). Only Trivy SARIF goes to the Security tab (one upload per category: trivy-fs, trivy-config, trivy-image); gitleaks and Semgrep SARIF stay artifacts. A `workflow_call` caller must grant `security-events: write` on the calling job, else the upload fails. Each scanner job also writes a findings count per level to the job summary.
- Actions are pinned to a commit SHA with the version in a comment; trivy-action never by tag. Renovate updates them (template `renovate.json`). A gitleaks version bump also needs the new `GITLEAKS_SHA256` from the release's checksums file.

## Triage
- Never dismiss a finding anywhere else (not in Dependabot alerts, not in a second scanner): the suppression file is the record.
- Every entry has a reason and an expiry (`CVE-2026-00000 exp:2027-03-31` in `.trivyignore`, reason in the comment above). Expiry at most 90 days; an expired entry fails the scan again, then fix or renew with a new reason.
- Prefer the fix: Renovate opens vulnerability PRs (fed by Dependabot alerts, which stay on but are not triaged).

## Paid opt-ins (per customer; replace `security.yml`, ADR-0006 stays)
Remove `security.yml` and its suppression files when you opt in.

**Aikido** (Basic: PR gate, EU region; Pro: multibranch, malware, release gating). AutoFix PRs stay off (Renovate owns update PRs).
- Aikido watches hand-picked branches only, no patterns (Free and Basic: default branch only).
- Hotfix-branch checklist: cutting `hotfix/YYYY.N` → add the branch in Aikido; dropping it → remove it. Automate through Aikido's API if it allows (unverified).
- Optional Zen: in-app runtime firewall (injection, SSRF, bot protection) added as a package in the host; it protects a running service and does not replace the PR gate. Verify the .NET support and the overhead in a test environment before production.

**GitHub Code Security + Secret Protection** (needs GitHub Team): CodeQL, Copilot Autofix, secret scanning with push protection and validity checks, all in the Security tab. Make CodeQL, secret scanning and dependency review required checks.
