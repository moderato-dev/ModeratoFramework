# ADR-0038: Branching and release strategy: trunk, release branches, upstream-first backports

Proposed · framework · 2026-12-16

## Context
- Support window (owner, #79): current major + previous major, the previous one only about one month so apps can move.
- Integration is mostly AI agents, one PR per issue, a human reviewer. Stories are complete when merged; feature flags possible, not the norm.
- Releases: weekly patches, critical CVEs as soon as possible, preview channel `X.Y.0-preview.N` from main. Versions immutable, floating aliases (npm `latest`/`next`/`v1-lts`; image `1.4`/`1`/`latest`/`edge`). Traced by immutable tag + generated changelog linking issues (ADR-0015); stories and ADRs explain the why.
- CI runs only on ready (non-draft) PRs (Actions minutes). One version for everything (ADR-0007).
- Research:

|Model|Gist|Fit|
|-|-|-|
|git-flow (Driessen 2010)|Long-lived `develop` + `main`, release/hotfix branches merged back into both: 2–3 merges per fix|Driessen 2020: use simpler flows for continuously delivered software; fits several supported versions|
|GitHub flow|Short branches into `main`, deploy from `main`|No way to support an older major|
|Trunk-based + branch for release (trunkbaseddevelopment.com)|Release branches cut late, never merged back; fixes land on trunk and are cherry-picked. "Forgetting means a regression weeks later"|Fits; needs a rule against forgotten backports|
|GitLab flow|Upstream first: fix on the newest branch, then downstream|Same rule as trunk-based|
|DORA|≤3 active branches, short-lived branches, no code freezes correlate with delivery performance|Argues against `develop`|

- Peers: .NET (merge to `main`, `/backport to release/X.0` bot, servicing approval), Kubernetes (cherry-pick newest → oldest), Angular (target labels, cherry-pick), Node.js (staging branches, backport labels). None use git-flow merge-back.

## Decision
- **Trunk-based development with release branches and upstream-first backports.**

|Branch|Role|Lifetime|
|-|-|-|
|`main`|Current major; one PR per issue, squash merged (ADR-0015)|Permanent|
|`release/N.x`|Previous major; cut from the last `vN.*` tag only when N+1 ships|Until the support window ends (~1 month), then archived|
|`feature/*`, agent branches|One issue|Hours to days|

- **Upstream first:** a fix lands on `main` with a test. Label `backport/N.x` → bot or agent opens the cherry-pick PR to `release/N.x`. A CI check fails a PR into `release/*` that does not reference its merged `main` PR (or explains why `main` is unaffected).
- **Dependency bumps** are regenerated per branch by Renovate (ADR-0037), not cherry-picked: lock files differ per branch.
- **Releases:** immutable GitHub releases from tags `vX.Y.Z`; changelog from PR titles linking issues (git-cliff, ADR-0015). Release workflow refuses to republish a version and adds attestations (ADR-0013). Weekly patch from `main` (and `release/N.x` when it has backports); critical CVE: patch as soon as possible on every supported branch.
- **Previews:** `vX.Y.0-preview.N` tagged from `main`; aliases `next` / `edge`.
- **Now:** until M4 everything stays on `feature/framework-build-out`. After M4: first merge to `main`, then one PR per issue.

## Rejected
|Alternative|Why|
|-|-|
|git-flow|Long-lived `develop`, 2–3 merges per fix, merge conflicts between agent PRs; Driessen himself advises against it for continuous delivery|
|GitHub flow only|Cannot patch the previous major|
|Merge release branches back into `main`|Old code flows forward; upstream first makes it unnecessary|
|Fix on the release branch first, forward-port later|Forgotten forward-port = regression in the next major|

## Pros and cons vs git-flow
|Aspect|Trunk + release branches|git-flow|
|-|-|-|
|Active branches|`main` + at most one `release/N.x`|`main`, `develop`, release, hotfix|
|Work per fix|1 PR on `main` + 1 cherry-pick PR when backported|Hotfix + merge into `main` + merge into `develop`|
|Agent PRs|Short, against one moving target|Stacked on a long-lived `develop`|
|Integration staging|Complete stories + preview channel|`develop`|
|Guarantee fixes reach newest code|Rule + CI check|Merge-back (structural)|
|Traceability|Backport has its own SHA; linked via PR reference + label|Same commit on both branches|
|CI minutes|One pipeline per ready PR|Extra runs per merge-back|

|What it gives back|What we lose → replacement|
|-|-|
|Fewer branches and merges, less conflict churn for agents|Automatic merge-back guarantee → upstream-first rule + CI check|
|`main` is always releasable; previews straight from it|`develop` staging branch → complete stories, previews, feature flags when needed|
|Matches .NET, Kubernetes, Angular, Node.js tooling (backport bots, labels)|Same SHA on all branches → backport PR references its `main` PR|

## Consequences
- To build (after M4): `backport/N.x` label + cherry-pick workflow, release-branch reference check, release workflow per tag, Renovate config per branch.
- Branch protection on `main` and `release/*`: PR required, CI on ready PRs, no direct pushes.
- Scope: framework only. Apps built on Moderato have their own release process (CalVer tags; template default: immutable tags + changelog + deployment records per environment, approvals/change records configurable per customer), see #81.
