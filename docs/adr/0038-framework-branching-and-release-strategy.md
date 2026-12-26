# ADR-0038: Branching and release strategy: trunk, release branches, upstream-first backports

Accepted · framework · 2026-12-16

Amendment decided 2026-12-16 (owner, #106): only the release workflow makes a version; committed files carry `0.0.0-dev`. Built 2026-12-17: npm alias `latest-N` instead of `vN` (npm refuses dist-tags that are SemVer ranges)

## Amendment 2026-12-17 (owner): release quality (#152)
Supersedes the cadence, branch and preview parts below where they differ; built in #152–#156. Branches: the framework (SemVer) cuts `release/X.Y` per minor; apps built on Moderato (CalVer): `hotfix/YYYY.N` (ADR-0046). Below, `release/N.x` means the previous-major branch, kept only for majors.
- **Channels:** every minor goes beta (`X.Y.0-beta.N`, from `main`; the `next`/`edge` aliases point to the newest beta) → stable. The preview channel (`N.0.0-preview.M`) stays for majors only. Patches carry only fixes and updates, from the minor's release branch `release/X.Y` (cut at the beta; fixes land on `main` first and are cherry-picked); patch gates: the PR gate + deterministic E2E on the packages, no soak, no AI run.
- **Heavy tests run only when going into a release**, never per PR or nightly.
- **Beta → stable gates (minors):** (a) deterministic E2E on the published beta packages in a clean container (`dnx Moderato.Cli new`, add module, add feature, build, test, E2E-fast); (b) docs-as-tests: every command block in Getting started, the CLI help and the skills runs in a scratch repo, drift fails; (c) dogfood soak: the factory and Ticketing run on the beta for a configurable period (default 3 days) with no open `beta-blocker` issue; (d) AI follows the manual once per beta: Haiku with only the docs in an empty repo must reach a running app plus one feature; Sonnet only if Haiku fails (unclear docs vs model limits); tokens and outcome go in the release notes.
- **Promotion:** automatic once every gate is green and the soak is over; at first the owner also confirms with a manual `promote` dispatch (the Free plan has no required reviewers on private repos), switchable off by a repo variable.
- **Budgets:** Actions minutes and Claude usage per release are estimated in MAINTAINING.

## Amendment 2026-12-22 (owner): pre-1.0 releases, wave branches, branch cleanup
Holds until 1.0 or until the factory takes over; supersedes the parts below where they differ.
- **Releases:** everything stays on previews, `0.1.0-preview.N` from `main` (channel `preview`; the beta channel is not built). A wave is a release; a phase only groups work. No stable release yet.
- **Branches:** `main` ← one branch per release (`feature/<release>`, from `main`) ← one `fix/<issue>` branch per issue. Issue branches merge into the release branch after an independent review; one pull request takes the release branch to `main` (merge commit), then the preview is published.
- **Autonomy:** merge to `main` and publish previews on green gates; the owner reviews afterwards and feedback becomes prioritised issues. Stable releases and decisions stay the owner's.
- **Cleanup:** a branch is deleted once merged. A `spike/<issue>-<name>` branch is referenced from its issue and deleted when that issue is implemented or refined into a plan (ADR, follow-up issues); the issue records the last commit.

## Amendment 2026-12-23 (owner, #411): promotion reuses the preview's tag
- A later beta or stable release is promoted from a preview's tagged commit and reuses the files generated there (`llms.txt`, ADR-0014); they are not generated again from a branch. The channels themselves: #152.

## Amendment 2026-12-23 (#79): support window and third-party breaks
- **Window:** current major + the previous one for one month; the previous one gets patches where possible.
- **A breaking third-party package is the framework's problem first:** an adapter or an own type keeps the Moderato API the same. Not possible → it is a breaking change of ours: next major only, `[Obsolete]` where the old API can stay, a code fix, an upgrade guide.
- **A CVE in a dependency** is patched as any CVE (cadence below). Fixed only in a breaking third-party version → the patch absorbs it with an adapter.
- **Apps** patch on `hotfix/YYYY.N` (ADR-0046); the `release/<year>.<minor>` branches named here before are gone.

## In short
- **Trunk-based:** `main` + `release/X.Y` per minor (amendment) + `release/N.x` for the previous major (~1 month). No `develop`, no merging back.
- **Upstream first:** a fix lands on `main` with a test, then is backported.
- **Backports are deterministic, no AI:** label `backport release/X.Y` (or `release/N.x`) → `korthout/backport-action` cherry-picks and opens the PR; on a conflict it stops and comments, and a human resolves it (an agent only if the owner asks).
- Only fixes and security fixes are backported, never features. A CI check requires every `release/*` PR to reference its `main` PR (Renovate PRs exempt).
- Dependency bumps are regenerated per branch by Renovate, not cherry-picked.
- Releases: fixes are batched into **one weekly release** (fewer releases, merges and update PRs = less cost); a feature or other release in between takes pending fixes along; **critical and high CVEs ship immediately** on every supported branch. Version from the commits: minor if a `feat:` merged, else patch. Breaking changes land on `main` only when the next major starts (old API `[Obsolete]` first), then ship as previews (majors only; minors go beta, see the amendment). Immutable tags, previews from `main`.
- Why: fewer branches and merges for agent PRs; same model as .NET, Kubernetes, Angular and Node.js.

## Context
- Support window (owner, #79): current major + previous major, the previous one only about one month so apps can move.
- Integration is mostly AI agents, one PR per issue, a human reviewer. Stories are complete when merged; feature flags possible, not the norm.
- Releases (owner, 2026-12-16): patch to production as fast as is affordable: fixes batched weekly to save cost, critical and high CVEs immediately; preview channel `X.Y.0-preview.N` from main (minors: beta, see the amendment). Versions immutable, floating aliases (npm `latest`/`next`/`latest-1` = newest release of the previous major during its support window; image `1.4`/`1`/`latest`/`edge`). Traced by immutable tag + generated changelog linking issues (ADR-0015); stories and ADRs explain the why.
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
|`release/N.x`|Previous major; cut from the last `vN.*` tag when work on N+1 starts (before its first breaking PR)|Until the support window ends (~1 month after `vN+1.0.0`), then archived|
|`release/X.Y`|Current minor (amendment); cut from `main` at its first beta, patches by cherry-pick|Until the next minor's stable release|
|`feature/*`, agent branches|One issue|Hours to days|

- **Upstream first:** a fix lands on `main` with a test, then is backported.
- **Backports: deterministic, no AI.** Workflow `backport.yml` with [`korthout/backport-action`](https://github.com/korthout/backport-action) (MIT, maintained: v5.1.0 on 2026-12-12), pinned to a release commit SHA (v5.1.0 = `9dce6d1`):
  - Trigger: `pull_request_target` `closed` + `labeled`, so the label works before or after merge. The action uses the label's capture group as the target branch name as-is (no mapping), so the label names the full branch: `backport release/X.Y` or `backport release/N.x` with `label_pattern: ^backport (release/[^ ]+)$`.
  - It cherry-picks the merged PR's commits with `-x`, opens the PR to the labelled branch titled `[Backport <branch>] <title>`, and comments on the original PR. Body: `pull_description: "Backport of #${pull_number}\n\n${pull_description}"`, so the original body and its `#<issue>` reference are copied (the default body leaves them out).
  - Conflict: `experimental: '{"conflict_resolution": "fail"}'` (the default; the option lives inside the `experimental` JSON input): it stops and comments on the original PR with the commands to finish the cherry-pick. Not `draft_commit_conflicts`: it would open a draft PR, and draft PRs get no CI here. A human resolves it; an agent only if the owner asks. AI credits are spent only there, by choice.
  - Token: a GitHub App token, because PRs opened with `GITHUB_TOKEN` do not start CI. Public repo: an Actions policy must allow `pull_request_target` for this workflow (GitHub blocks it by default since 2026-12-02).
- **Backport rules:** only `fix:` and security fixes, never features. Backport PRs are ready PRs (CI runs once). A CI check fails a PR into `release/*` that does not reference its merged `main` PR (or explain why `main` is unaffected). Exempt: Renovate's PRs (author `renovate[bot]`), which are regenerated per branch, not backported.
- **Dependency bumps** are regenerated per branch by Renovate (ADR-0037), not cherry-picked: lock files differ per branch.
- **Releases:** immutable GitHub releases from tags `vX.Y.Z`; changelog from PR titles linking issues (git-cliff, ADR-0015). Release workflow refuses to republish a version and adds attestations (ADR-0013).
- Previews 0.1.0-preview.1 to .9 are from before the repository went public; their numbers are never used again (GitHub refuses the tag name of a deleted immutable release), so numbering goes on at .10 (#516).
  - **Cadence (owner):** fixes are batched into one weekly release from the minor's `release/X.Y` (and from `release/N.x` when it has backports; amendment): fewer releases, merges and update PRs in apps = less cost. A feature or other release in between takes all pending fixes along. **Critical and high CVEs** are released immediately on every supported branch.
  - **Version from the commits** since the last tag (`bumpLevel` in `scripts/lib/release.mjs`, Conventional Commits): `!` or a `BREAKING CHANGE` footer = major (minor on 0.x), `feat` = minor, `fix`/`perf`/`docs` = patch; other types alone release nothing. A breaking commit on a `release/*` branch fails the run.
  - **Breaking changes:** on `main` the new API is added next to the old one (old one `[Obsolete]`, code fix and upgrade guide ready), so minors stay compatible. The breaking part (removal, changed behaviour) merges only when the next major starts: `release/N.x` is cut from the last `vN.*` tag first, then `main` takes the breaking PRs and ships them as `vN+1.0.0-preview.M` until `vN+1.0.0`.
  - **Only the pipeline makes a version (owner, #106):** committed files (`version.json`, packages, SDK, npm manifests, templates, plugins, devcontainer tag) carry the dev placeholder `0.0.0-dev`; local packs use it too. `release.yml` stamps the release version at pack time (`sync-version --set`, never committed); `sync-version --check` fails on a committed real version. Same on `main` and `release/*`: the version comes from that branch's tags and commits.
  - **`release.yml`** (logic in `scripts/lib/release.mjs`, tested): dispatched from `main` or a `release/*` branch (no tag trigger: it stamps and tags itself) (channel `release`, `beta` (amendment, to build in #152) or `preview`; the version from the commits). Refuses another branch, nothing releasable, and a version that already has a tag or release. Stamps, packs, runs the consumer smoke on the packed artifacts (#203: fresh app, throwaway feeds, nothing is published if it fails), publishes to GitHub Packages (ADR-0013), pushes the devcontainer image, moves the aliases, then creates the GitHub release (the tag is pushed right after the plan; notes: git-cliff, sliced per version). Weekly batch = dispatched by hand, no schedule (Actions minutes).
  - **Floating aliases** move only when no newer version holds them: npm `latest` (newest release), `latest-N` (newest of major N), `next` (newest beta; a major's previews only under their own dist-tag); image `X.Y.Z`, `X.Y`, `X`, `latest`, `edge`. A version is published under its own dist-tag, so npm never moves `latest` by default.
- **Previews (majors only):** `vN.0.0-preview.M` tagged from `main`. Minors: `X.Y.0-beta.N` and aliases `next` / `edge` (amendment).
- **Now:** until M4 everything stays on `feature/framework-build-out`. After M4: first merge to `main`, then one PR per issue.

## Rejected
|Alternative|Why|
|-|-|
|git-flow|Long-lived `develop`, 2–3 merges per fix, merge conflicts between agent PRs; Driessen himself advises against it for continuous delivery|
|GitHub flow only|Cannot patch the previous major|
|Merge release branches back into `main`|Old code flows forward; upstream first makes it unnecessary|
|Fix on the release branch first, forward-port later|Forgotten forward-port = regression in the next major|
|An AI agent opens every backport|A cherry-pick is mechanical: the action is deterministic and free; AI only for conflicts, on request|

## Pros and cons vs git-flow
|Aspect|Trunk + release branches|git-flow|
|-|-|-|
|Active branches|`main` + `release/X.Y` per minor + one `release/N.x`|`main`, `develop`, release, hotfix|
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
- To build (after M4): `backport release/<branch>` label + `backport.yml` + GitHub App, release-branch reference check, release workflow per release branch, Renovate config per branch.
- Branch protection on `main` and `release/*`: PR required, CI on ready PRs, no direct pushes.
- Scope: framework only. Apps built on Moderato have their own release process (CalVer tags and `hotfix/YYYY.N` branches, ADR-0046; template default: immutable tags + changelog + deployment records per environment, approvals/change records configurable per customer), see #81.
