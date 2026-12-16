# ADR-0037: Security scanning and dependency updates

Proposed · framework · 2026-12-16

## Context
- Applies to (A) the framework repo, which will be public, and (B) private customer apps built from the template (#80).
- The framework is a library and a template, not a running service. Customer apps are running ASP.NET Core services on Azure.
- Dependabot security PRs only target the default branch: release branches get no CVE PRs. Two bots that both open update PRs give duplicates and double the CI minutes.
- Running two scanners on one repo doubles the triage: every finding is dismissed twice.
- ADR-0006 "nothing paid by default" applies. Paid tools can only be per-customer opt-ins.
- Prices and plan contents below were checked on 2026-12-16. Items marked *(unverified)* were not confirmed in a primary source.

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
|PR gate (check on PRs)|CodeQL check + dependency review, required via rulesets|same|**-**|**"CI gating & PR Decorations"**|yes|OSS jobs as required checks|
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

## Decision
**Owner decisions (2026-12-16):**
- **One responsibility, one tool.** Never two scanners on one repo: it doubles the triage.
- **Renovate opens all update PRs** (all branches, see below). **Dependabot: alerts only**: version and security PRs stay off. Aikido AutoFix PRs stay off.
- **Customer apps:** the app template ships a free `.github/workflows/security.yml` by default with OSS scanners: gitleaks CLI (secrets), Trivy `fs` + `image` (SCA, licences, Dockerfile, container), PSRule for Azure (Bicep), and an optional ZAP baseline job against a deployed test URL. Actions pinned to a SHA; Renovate keeps them current.
- **Both paid opt-ins are documented** per customer, replacing `security.yml` (one scanner per repo):
  - Aikido Basic (PR gate, EU region) or Pro (multibranch, malware, release gating), optionally Zen for runtime protection.
  - GitHub Team + Code Security + Secret Protection (CodeQL, Copilot Autofix, validity checks, everything in the Security tab).
- **ADR-0006 stays:** nothing paid by default; paid tools are per-customer opt-ins.
- **Framework releases:** an immutable tag (GitHub immutable releases) and a generated changelog that links the issues and tickets (ADR-0015, ADR-0038).

**Open: the framework repo (A).** Recommendation: **GitHub native, free** once public: CodeQL (C#, JS/TS, Actions) + Copilot Autofix, secret scanning + push protection, Dependabot alerts, dependency review, all as required checks through rulesets. Add Trivy `fs` + `image` for the devcontainer image with SARIF upload, so all findings sit in one Security tab.
- Why:
  - $0 and inside ADR-0006, with a real PR gate. Aikido Free has no PR gate, scans every 3 days, has no malware detection or SBOM, and covers only the default branch; the gate needs Basic (€300 per month).
  - What only Aikido adds, DAST, CSPM and Zen, needs a running service or a cloud account. The framework repo is a library: it has neither. Those matter for customer apps, where the opt-in sits.
  - Reachability and malware detection are the real losses. Renovate's `minimumReleaseAge` and lock files limit the malware risk; Pro would be the first paid step if that is not enough.
- Owner decides: GitHub native free (recommended) or Aikido (Free without a gate, or Basic).

**Renovate:** config is read from the default branch.
- `baseBranchPatterns: ["$default", "/^release\\/.*/"]`: a newly cut release branch is covered automatically.
- Per-branch rules (`packageRules` + `matchBaseBranches`):

|Branch|Updates|Grouping|Schedule|Automerge on green CI|
|-|-|-|-|-|
|default (`main`)|all types|per ecosystem: .NET, npm, Actions, container|one weekly window before the weekly patch release; `minimumReleaseAge` 3 days|patch + devDependency groups; majors reviewed (ADR-0006)|
|`release/*`|patch only|per ecosystem|same window|patch|
|any|vulnerability fixes|separate PR|immediately (ignore schedule)|patch|

- Bot bumps are regenerated per branch by Renovate, never cherry-picked. Code fixes stay upstream-first.
- **Apps:** the template ships the same config (#80). The regex covers hotfix/release branches per live CalVer version.
- The `Moderato*` group (SDK, `Moderato.*`, `@moderato/*`, devcontainer tag) automerges patches only where the app's risk analysis allows: critical flows E2E-covered and integrations covered. Otherwise it is reviewed.
- CI minutes: grouping + one weekly window keep it to about 4 bot PRs per branch per week, plus vulnerability PRs.

## Rejected
|Alternative|Why|
|-|-|
|Dependabot only|No CVE PRs on release branches; weak per-branch rules|
|Dependabot + Renovate both opening PRs|Duplicate PRs, double CI minutes|
|Aikido AutoFix as the update bot|10 fixes/month on Free, default branch only, no grouping or schedule|
|GitHub native + Aikido on one repo|Duplicate findings, triaged twice|
|A paid scanner in the template by default|Breaks ADR-0006; the customer chooses and pays|
|Aikido Free as the framework gate|No PR gate on Free|

## Consequences
- One PR stream per branch, grouped and weekly. One scanner per repo. The required checks decide automerge.
- Customer apps get a free baseline; DAST, CSPM and runtime protection are only available through the Aikido opt-in or self-run ZAP.
- To do:
  - Owner: decide the framework-repo scanner (see Decision).
  - Replace `.github/dependabot.yml` with alerts only: remove the `updates` entries, keep the dependency graph and alerts on.
  - Add `renovate.json` to the framework repo and the template (#80); install the Renovate app.
  - Template: add `security.yml` (SHA-pinned) and a security page in the skills describing both paid opt-ins.
  - On going public: turn on the chosen scanner and add its checks to the rulesets of `main` and `release/*`; turn on immutable releases.
