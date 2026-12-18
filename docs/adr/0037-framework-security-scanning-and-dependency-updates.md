# ADR-0037: Security scanning and dependency updates

Accepted · framework · 2026-12-16

## In short
- **One responsibility, one tool;** never two scanners on one repo (double triage). Apps triage dependency CVEs in one place: Trivy (`.trivyignore`).
- **Renovate** opens all update PRs, on `main` and `release/*`; automerges patches and devDependency minors on green CI. Dependabot alerts stay on only as Renovate's CVE feed, never triaged.
- **Amendment (#134, owner 2026-12-17):** until Renovate runs in the framework repo (#103), Dependabot opens one weekly PR for the whole framework (one multi-ecosystem group: NuGet, npm, Actions, Docker); the Ticketing sample follows once the Moderato feed is published (#164). Renovate takes it over with #103.
- **Cut-over (#103, owner action):** `renovate.json` is in the repo but inert until the Renovate GitHub app is installed. Renovate reads config from `main`: after the phase PR merges, install the app and merge, right then, a prepared change that deletes the `updates` and `multi-ecosystem-groups` entries from `.github/dependabot.yml` (alerts stay on, never dismissed). Do not run both bots.
- **Customer apps** get a free OSS `security.yml` from the template: gitleaks, Trivy, PSRule for Azure; Semgrep and ZAP optional. It fails on high/critical and runs on ready PRs, on demand and before a release.
- Paid opt-ins per customer replace it: Aikido Basic/Pro, or GitHub Code Security + Secret Protection. ADR-0006 stays: nothing paid by default.
- **Framework repo:** runs the same `security.yml` until public; then GitHub native free (CodeQL, secret scanning, Dependabot alerts, dependency review as required checks, plus Trivy `image` for the devcontainer image) (owner, 2026-12-16). Paid or extra tools come later, when needed.
- Why: GitHub native is $0 with a real PR gate on a public repo; what only Aikido adds (DAST, CSPM, Zen) needs a running service, which a library lacks.

## Context
- Applies to (A) the framework repo, which will be public, and (B) private customer apps built from the template (#80).
- The framework is a library and a template, not a running service. Customer apps are running ASP.NET Core services on Azure.
- Dependabot security PRs only target the default branch: release branches get no CVE PRs. Two bots that both open update PRs give duplicates and double the CI minutes.
- Running two scanners on one repo doubles the triage: every finding is dismissed twice.
- ADR-0006 "nothing paid by default" applies. Paid tools can only be per-customer opt-ins.
- Prices and plan contents below were checked on 2026-12-16. Items marked *(unverified)* were not confirmed in a primary source.

- The full capability matrix and the cost table are in the [appendix](#appendix-comparison).

## Decision
**Owner decisions (2026-12-16):**
- **One responsibility, one tool.** Never two scanners on one repo: it doubles the triage. Where `security.yml` runs, **Trivy is the one triage place for dependency CVEs** (`.trivyignore`, every entry with a reason and an expiry date). Dependabot alerts stay on only because Renovate reads them to open fix PRs: nobody triages or dismisses them (Renovate skips dismissed alerts).
- **Renovate opens all update PRs** (all branches, see below); patches and devDependency minors automerge on green CI (amends ADR-0006 "minor later"). **Dependabot: alerts only**: version and security PRs stay off. Aikido AutoFix PRs stay off.
- **Customer apps:** the app template ships a free `.github/workflows/security.yml` by default (below).
- **Both paid opt-ins are documented** per customer, replacing `security.yml` (one scanner per repo):
  - Aikido Basic (PR gate, EU region) or Pro (multibranch, malware, release gating), optionally Zen for runtime protection.
    - Aikido watches hand-picked branches only (no patterns; Free and Basic: default branch only). Release checklist (owner, 2026-12-16): add a new `release/*` branch in Aikido when cutting it, remove it when dropped (automate through Aikido's API if it allows; *unverified*). `security.yml` still runs on every branch through workflow patterns, so a branch missing in Aikido stays covered.
  - GitHub Team + Code Security + Secret Protection (CodeQL, Copilot Autofix, validity checks, everything in the Security tab).
- **ADR-0006 stays:** nothing paid by default; paid tools are per-customer opt-ins.
- Release tags and changelog: ADR-0038.

**`security.yml`** (app template default; the framework repo runs it until public). Run times are estimates per job on a hosted runner.

|Job|Tool (licence)|Catches|Fails on|≈ Time|
|-|-|-|-|-|
|secrets|`gitleaks` CLI (MIT), full history on demand, PR diff otherwise|Committed keys, tokens, connection strings|any finding not in `.gitleaksignore`|< 30 s|
|deps|Trivy `fs` (Apache-2.0) on `packages.lock.json` + `pnpm-lock.yaml`|NuGet and npm CVEs incl. transitive|HIGH/CRITICAL with a fix (`--ignore-unfixed`)|< 1 min|
|iac|PSRule for Azure (MIT) on Bicep; Trivy `config` on the Dockerfile|Insecure Azure settings (public access, TLS, missing diagnostics), Dockerfile root user, unpinned base|PSRule `Error` level; Trivy HIGH/CRITICAL|1–2 min|
|image|Trivy `image` on the built container|OS and runtime package CVEs in the image|HIGH/CRITICAL with a fix|2–4 min incl. build|
|sast (optional)|Semgrep CE (engine LGPL-2.1; registry rules under the Semgrep Rules License v1.0: internal use allowed); CodeQL instead when the repo is public or has Code Security|Injection, unsafe deserialisation, crypto misuse; single-file only (cross-file taint is Semgrep Pro)|`ERROR` severity|1–3 min|
|dast (optional, per customer)|OWASP ZAP baseline (Apache-2.0) against a running test environment, issue writing off|Missing headers, cookie flags, info leaks (passive)|alerts set to `FAIL` in the rules file (high risk)|2–5 min|

- **Dependency CVEs: Trivy `fs`, not `dotnet list package --vulnerable` + `pnpm audit` or OSV-Scanner.** One tool covers both ecosystems from the lock files (ADR-0022) without a restore, plus Dockerfile and image: one suppression file (`.trivyignore`, every entry with a reason and expiry). `dotnet list` needs a full restore and `pnpm audit` covers npm only (two tools); OSV-Scanner is equivalent for SCA but would add a second tool next to Trivy for the image.
- **Licences: not in the `deps` job.** Trivy reads NuGet licences only from `.nuspec` files in the restored global packages folder and npm licences from `node_modules`, so it needs a restore. The approved package list (ADR-0006: `Directory.Packages.props`, `package.json`) is reviewed by a human per new package; a licence scan after the CI restore can be added per customer.
- **Bicep: PSRule for Azure**, not Trivy: Trivy only reads Bicep after `bicep build`; PSRule expands it itself and knows the Azure Well-Architected rules.
- **Results:** job summary (findings table) + SARIF as a workflow artifact. SARIF upload to the Security tab only where code scanning exists (public repo or Code Security), so the upload step is conditional.
- **Triggers:** ready PRs (`pull_request` `opened`/`synchronize`/`reopened`/`ready_for_review`, skipped for drafts), `workflow_dispatch`, and `workflow_call` from the release workflow. No schedule (Actions minutes): new CVEs in unchanged dependencies arrive as Renovate vulnerability PRs (fed by Dependabot alerts, free on private repos too), which run `security.yml` again.
- **Maintenance:** actions and tool versions pinned to a commit SHA / exact version; Renovate updates them in the weekly window. Triage = the suppression files: `.gitleaksignore`, `.trivyignore`, PSRule's `ps-rule.yaml`, plus Semgrep's `.semgrepignore` and ZAP's rules file when enabled.
```yaml
on:
  pull_request: { types: [opened, synchronize, reopened, ready_for_review] }
  workflow_dispatch:
  workflow_call:
permissions:
  contents: read
jobs:
  deps:
    if: github.event.pull_request.draft != true
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@<sha>
      - uses: aquasecurity/trivy-action@<sha>   # never a tag (CVE-2026-33634)
        with: { scan-type: fs, severity: 'HIGH,CRITICAL', ignore-unfixed: true, exit-code: 1, format: sarif, output: trivy-fs.sarif }
      - uses: actions/upload-artifact@<sha>
        if: always()
        with: { name: trivy-fs, path: trivy-fs.sarif }
  # secrets, iac, image: same shape; sast, dast: behind repository variables
```

**Framework repo (A): GitHub native, free** once public (owner, 2026-12-16; extra tools later, when needed): CodeQL (C#, JS/TS, Actions) + Copilot Autofix, secret scanning + push protection, Dependabot alerts, dependency review, all as required checks through rulesets. Add only Trivy `image` for the devcontainer image with SARIF upload (dependency CVEs stay with Dependabot alerts here, one triage place), so all findings sit in one Security tab.
- Why:
  - $0 and inside ADR-0006, with a real PR gate. Aikido Free lists CI integration for dependency scans but no "CI gating & PR Decorations" (Basic, €300 per month); it scans every 3 days, has no malware detection or SBOM, and covers only the default branch. Higher tiers (Advanced and up) were not compared.
  - What only Aikido adds, DAST, CSPM and Zen, needs a running service or a cloud account. The framework repo is a library: it has neither. Those matter for customer apps, where the opt-in sits.
  - Malware detection is the real loss. Reachability is not wanted for the framework (owner, 2026-12-16): its packages are used in many ways, so every CVE is checked. Renovate's `minimumReleaseAge` and lock files limit the malware risk; Pro would be the first paid step if that is not enough.

**Renovate:** config is read from the default branch.
- `baseBranchPatterns: ["$default", "/^release\\/.*/"]`: a newly cut release branch is covered automatically.
- Per-branch rules (`packageRules` + `matchBaseBranches`):

|Branch|Updates|Grouping|Schedule|Automerge on green CI|
|-|-|-|-|-|
|default (`main`)|all types|per ecosystem: .NET, npm, Actions, container|one weekly window before the weekly release (ADR-0038); `minimumReleaseAge` 3 days|patches + devDependency minors; other minors and majors reviewed|
|`release/*`|patch only|per ecosystem|same window|patch|
|any|vulnerability fixes (`vulnerabilityAlerts`)|separate PR|immediately: Renovate ignores both the schedule and `minimumReleaseAge` for these, so a critical fix is not held 3 days|patch|

- **Vulnerability PRs on release branches (verified in Renovate's source, `lib/workers/repository/init/vulnerability.ts`, 2026-12-16; not stated in the docs):** Renovate turns the repo's open Dependabot alerts into package rules (package + vulnerable range) once per run and applies them on every base branch, so `release/*` gets a fix PR when it has the vulnerable version. Limit: GitHub raises alerts from the default branch only, so a dependency that is vulnerable only on a release branch (already upgraded or removed on `main`) raises no alert. Covered by Trivy `fs` in `security.yml` on every release-branch PR and before each release (`workflow_call`), and optionally `osvVulnerabilityAlerts: true` (OSV, direct dependencies only, NuGet and npm included).
- Bot bumps are regenerated per branch by Renovate, never cherry-picked. Code fixes stay upstream-first.
- **Apps:** the template ships the same config (#80). Base branches: `$default` (the app's integration branch, `develop` in `git-workflow`) and `/^release\//` (live `release/<version>` branches, e.g. `release/1.4.1`); `hotfix/*` branches are short-lived PR branches, not Renovate bases.
- The `Moderato*` group (SDK, `Moderato.*`, `@moderato-dev/*`, devcontainer tag) automerges patches only where the app's risk analysis allows: critical flows E2E-covered and integrations covered. Configured in `renovate.json` as one `packageRules` entry with `automerge` (template default `false`); the app sets it to `true` once its risk analysis is recorded (ADR-0010). Otherwise it is reviewed.
- CI minutes: grouping + one weekly window keep it to about 4 bot PRs per branch per week, plus vulnerability PRs.

## Rejected
|Alternative|Why|
|-|-|
|Dependabot only|No CVE PRs on release branches; weak per-branch rules|
|Dependabot + Renovate both opening PRs|Duplicate PRs, double CI minutes|
|Aikido AutoFix as the update bot|10 fixes/month on Free, default branch only, no grouping or schedule|
|GitHub native + Aikido on one repo|Duplicate findings, triaged twice|
|A paid scanner in the template by default|Breaks ADR-0006; the customer chooses and pays|
|Aikido Free as the framework gate|No PR gating on Free|
|Dependabot alerts + Trivy `fs` both triaged|Every CVE triaged twice|

## Consequences
- One PR stream per branch, grouped and weekly. One scanner per repo. The required checks decide automerge.
- ADR-0006 amended: devDependency minors automerge on green CI. ADR-0013/ADR-0015 amended: GitHub (public framework repo) instead of Azure DevOps.
- Customer apps get a free baseline; DAST, CSPM and runtime protection are only available through the Aikido opt-in or self-run ZAP.
- To do:
  - Replace `.github/dependabot.yml` with alerts only: remove the `updates` entries, keep the dependency graph and alerts on.
  - Add `renovate.json` to the framework repo and the template (#80); install the Renovate app.
  - Template: add `security.yml` (SHA-pinned) and a security page in the skills describing both paid opt-ins.
  - On going public: turn on the chosen scanner and add its checks to the rulesets of `main` and `release/*`; turn on immutable releases.

## Appendix: comparison
### Capability matrix
Sources: [Aikido pricing](https://www.aikido.dev/pricing) (plan cards and the "Compare plans" table), [GitHub pricing](https://github.com/pricing), [GitHub security plans](https://github.com/security/plans).

|Capability|GitHub public (free)|GitHub private (Team + add-ons)|Aikido Free|Aikido Basic|Aikido Pro|Free OSS complement|
|-|-|-|-|-|-|-|
|SCA alerts (CVEs)|Dependabot alerts|Dependabot alerts (free on private too)|yes|yes|yes|Trivy `fs`; Renovate vulnerability PRs|
|Reachability|-|-|yes|yes|yes|-|
|Malware in dependencies|-|-|-|-|**yes**|-|
|Licences|dependency graph only|same|licence scanning|+ risky licence detection, compliance|same|Trivy `--scanners license`|
|SBOM export|yes (dependency graph)|yes|-|yes (CycloneDX, SPDX, CSV)|yes|Trivy, `dotnet CycloneDX`|
|SAST|CodeQL (C#, JS/TS, Actions) ([languages](https://docs.github.com/en/code-security/code-scanning/introduction-to-code-scanning/about-code-scanning-with-codeql))|CodeQL (Code Security)|yes; no AutoTriage, no code quality|yes|+ custom rules|Roslyn analyzers already in the build|
|AI SAST / AI fixes|Copilot Autofix|Copilot Autofix|AI SAST credit based; 10 AutoFixes/month|unlimited AutoFix, AutoTriage, 25 credits|100 credits|-|
|Secrets|secret scanning + push protection|same + validity checks, custom patterns (Secret Protection)|yes + liveness, pre-commit blocking|same|same|gitleaks|
|IaC (Bicep, Terraform, Dockerfile)|-|-|yes *(Bicep coverage unverified)*|yes|yes|PSRule for Azure (Bicep), Checkov (Bicep, Terraform, Dockerfile), Trivy (Bicep only after `bicep build`)|
|Container images|-|-|2 images|50|100|Trivy `image`|
|CSPM (Azure posture)|-|-|1 cloud account|3|10|Microsoft Defender for Cloud free tier *(unverified)*|
|DAST: own app scan|-|-|yes, 1 domain|+ authenticated DAST, 3 domains|10 domains|OWASP ZAP baseline|
|Attack surface monitoring, API scanning|-|-|-|-|yes|-|
|Runtime protection (Zen in-app firewall)|-|-|yes, 500k requests/month|20M|40M|-|
|PR gate (check on PRs)|CodeQL check + dependency review, required via rulesets|same|CI integration for dependency scans, no gating|**"CI gating & PR Decorations"**|yes|OSS jobs as required checks|
|Multibranch scanning|yes (any branch with the workflow)|yes|-|-|**yes**|yes (workflow per branch)|
|Release gating|via required checks|same|-|-|"Release Quality Gating" (CLI)|CI job|
|Third-party results in one place|SARIF upload (code scanning, free on public)|SARIF upload needs Code Security ([docs](https://docs.github.com/en/code-security/code-scanning/integrating-with-code-scanning/uploading-a-sarif-file-to-github))|its own dashboard|same|same|job log + artifact; SARIF only where GitHub code scanning is on|
|IDE plugin|-|-|yes|yes|yes|-|
|On-prem scanner (code stays in-house)|-|-|-|-|yes|n/a (runs in CI)|
|Rescan frequency|every push|every push|every 3 days|on change *(unverified)*|on change *(unverified)*|every CI run|
|Limits|-|-|2 users, 10 repos|10-20 users, 100 repos|10-50+ users, 200 repos|Actions minutes|
|Price|$0|Team $4 + Code Security $30 + Secret Protection $19 per committer/month|$0|€300 / $350 per month incl. 10 users (15: €450, 20: €600)|€600 / $700 per month incl. 10 users|$0 + maintenance|
|EU data residency|no (github.com) |only GitHub Enterprise Cloud with data residency (EU on GHE.com) ([docs](https://docs.github.com/en/enterprise-cloud@latest/admin/data-residency/about-github-enterprise-cloud-with-data-residency))|EU region `app.aikido.dev` (AWS, data in region)|same|same + on-prem scanner|runs on GitHub runners|

Notes:
- **Aikido Zen supports .NET:** NuGet `Aikido.Zen.DotNetCore`, ASP.NET Core 6+ (tested up to .NET 10), endpoint routing only, 64-bit only; reports to Aikido every 10 minutes with an `AIKIDO_TOKEN` ([ASP.NET Core guide](https://help.aikido.dev/zen-firewall/zen-installation-instructions/zen-firewall-for-dotnet/aspnet-core)). The pricing table lists Node.js, Python, PHP, .NET, Java and Ruby runtime protection on every plan. Running it on .NET 11 is *unverified*. It is a runtime NuGet dependency, so it needs ADR-0006 approval per app.
- **Aikido PR gate** scans the branch diff for SCA, IaC, secrets, SAST, malware, licences and code quality, with a severity threshold per repo ([help](https://help.aikido.dev/pr-and-release-gating/aikido-ci-gating-functionality)). Container images are not named. GitHub turns the failing check into a merge block through a required status check.
- **Aikido data handling:** each scan clones into a fresh container; "after analysis, the data is wiped and the docker container is terminated". It keeps AutoFix diffs and call trees of AutoTriaged SAST findings ([help](https://help.aikido.dev/getting-started/setting-up-your-account/aikido-never-stores-your-code)).
- **GitHub add-ons:** only with GitHub Team or Enterprise. Billed per *active committer* (pushed in the last 90 days to a repo with the feature on; bots excluded) ([billing](https://docs.github.com/en/billing/concepts/product-billing/github-advanced-security)). Public repos get CodeQL, secret scanning, push protection and dependency review free, but no validity checks.
- **GitHub Free and private repos:** no rulesets or branch protection, so no required checks; 2,000 Actions minutes ([pricing](https://github.com/pricing)). Required checks on a private repo need Team ($4 per user per month).
- **No GitHub equivalent** for DAST, CSPM, attack surface monitoring or runtime protection.
- **OSS maintenance cost:** each tool is one workflow job plus a config file and a suppression list that someone triages. Pin actions to a commit SHA: `aquasecurity/trivy-action` tags were force-pushed to an infostealer in March 2026 ([Aqua](https://www.aquasec.com/blog/trivy-supply-chain-attack/), CVE-2026-33634). `gitleaks/gitleaks-action` v2 needs a licence key for organisation repos ([README](https://raw.githubusercontent.com/gitleaks/gitleaks-action/v2.3.9/README.md)); running the MIT `gitleaks` CLI directly avoids that. PSRule for Azure expands Bicep with the Bicep CLI ([docs](https://azure.github.io/PSRule.Rules.Azure/using-bicep/)). Checkov scans Bicep natively ([docs](https://www.checkov.io/7.Scan%20Examples/Bicep.html)). ZAP baseline opens and maintains a GitHub issue per target ([action](https://github.com/zaproxy/action-baseline)) and needs a deployed URL.

### Cost per month for a private customer app
|Option|5 committers|10 committers|Gate on PRs|EU residency|
|-|-|-|-|-|
|OSS `security.yml` on GitHub Free|$0|$0|no (no required checks on private Free)|n/a|
|OSS `security.yml` on GitHub Team|$20|$40|yes|n/a|
|GitHub Team + Code Security + Secret Protection|$265 ($20 + $150 + $95)|$530 ($40 + $300 + $190)|yes|no (Enterprise data residency only)|
|GitHub Team + Aikido Basic|$20 + €300|$40 + €300|yes|yes (EU region)|
|GitHub Team + Aikido Pro|$20 + €600|$40 + €600|yes, multibranch, malware|yes (+ on-prem scanner)|

- Aikido Basic and Pro include 10 users, so 5 and 10 committers cost the same. Annual billing is 10% less.
