# ADR-0037: Security scanning and dependency updates

Proposed · framework · 2026-12-16

## Context
- Applies to the framework repo and to apps built from the template (#80).
- Dependabot version updates exist today (`.github/dependabot.yml`), but Dependabot security PRs only target the default branch: release branches get no CVE PRs.
- Two bots that both open update PRs give duplicates and double the CI minutes. Every bot PR is a ready PR and runs the full gate.
- Bumped lock files conflict when cherry-picked between branches.
- GitHub code security (CodeQL, secret scanning + push protection, Dependabot alerts) is free for public repos. For private repos it costs per active committer per month: Code Security $30, Secret Protection $19.
- Aikido Free (checked on aikido.dev/pricing, 2026-12-16): 2 users, 10 repos, 10 AutoFixes/month, SCA, SAST, secrets, IaC, licences, 2 container images. It scans the default branch; scanning several branches costs extra.
- **PR checks are in Aikido Basic, not Free.** The pricing page lists "PR Security & Quality Checks" under Basic ("All Free features, plus:"). The PR gate scans SCA, IaC, secrets, SAST, malware and licences. Container images are not named in the PR gate docs. Per-scanner toggles and a severity threshold are set per repo. GitHub turns the failing check into a merge block through a required status check ([help](https://help.aikido.dev/pr-and-release-gating/aikido-ci-gating-functionality)).

## Decision
**Tools:** each responsibility has exactly one tool.

|Responsibility|Renovate|Aikido|GitHub (when public)|Dependabot|
|-|-|-|-|-|
|Dependency update PRs (all branches)|**yes**|AutoFix off|-|version + security PRs off|
|CVE PRs on release branches|**yes** (vulnerability PRs ignore schedule)|-|-|-|
|CVE/licence/malware alerts|-|**yes**|Dependabot alerts|alerts only (dependency graph)|
|PR gate (required check on ready PRs)|-|**yes** (SCA, SAST, secrets, IaC, malware, licences)|CodeQL check|-|
|Code scanning (SAST)|-|**yes**|CodeQL|-|
|Secrets|-|**yes**|secret scanning + push protection|-|
|IaC / containers|-|**yes** (containers: default branch scan)|-|-|
|Apps (template)|same config shipped|per app repo (counts against 10 repos)|per app repo, if public|alerts only|

- **Aikido** is a required check on ready pull requests. That needs Basic (paid), which conflicts with ADR-0006 "nothing paid": **the owner decides** between Basic, or Free plus a default-branch scan only, with the PR gate left to CodeQL once the repo is public.
- **Aikido AutoFix PRs off:** Renovate already opens the bumps. AutoFix would open duplicate PRs, and its 10 fixes/month do not cover release branches.
- **GitHub code security:** turn it on when the repo is public (free). While the repo is private, Aikido covers this; no paid GitHub Advanced Security.
- **Dependabot:** alerts only. Version PRs and security PRs stay off.

**Renovate:** config is read from the default branch.
- `baseBranchPatterns: ["$default", "/^release\\/.*/"]`: a newly cut release branch is covered automatically.
- Per-branch rules (`packageRules` + `matchBaseBranches`):

|Branch|Updates|Grouping|Schedule|Automerge on green CI (incl. Aikido)|
|-|-|-|-|-|
|default (`main`)|all types|per ecosystem: .NET, npm, Actions, container|one weekly window before the weekly patch release; `minimumReleaseAge` 3 days|patch + devDependency groups; majors reviewed (ADR-0006)|
|`release/*`|patch only|per ecosystem|same window|patch|
|any|vulnerability fixes|separate PR|immediately (ignore schedule)|patch|

- Bot bumps are regenerated per branch by Renovate, never cherry-picked. Code fixes stay upstream-first.
- **Apps:** the template ships the same config (#80). Apps usually have only `main`, or hotfix/release branches per live CalVer version; the regex covers them.
- The `Moderato*` group (SDK, `Moderato.*`, `@moderato/*`, devcontainer tag) automerges patches only where the app's risk analysis allows: critical flows E2E-covered and integrations covered. Otherwise it is reviewed.
- CI minutes: grouping + one weekly window keep it to about 4 bot PRs per branch per week, plus vulnerability PRs.

## Rejected
|Alternative|Why|
|-|-|
|Dependabot only|No CVE PRs on release branches; weak per-branch rules|
|Dependabot + Renovate both opening PRs|Duplicate PRs, double CI minutes|
|Aikido AutoFix as the update bot|10 fixes/month, default branch only, no grouping or schedule|
|Paid GitHub Advanced Security while private|$49 per committer per month for what Aikido covers; free once public|

## Consequences
- One PR stream per branch, grouped and weekly. The required checks decide automerge.
- To do:
  - Owner: decide on Aikido Basic for the PR gate (see Decision).
  - Replace `.github/dependabot.yml` with alerts only: remove the `updates` entries, keep the dependency graph and alerts on.
  - Add `renovate.json` to the framework repo and the template (#80); install the Renovate app.
  - Connect Aikido and install the Aikido PR Checks app. Add its check to the branch protection of `main` and `release/*`; turn AutoFix PRs off.
  - On going public: turn on CodeQL, secret scanning + push protection, Dependabot alerts.
