---
name: deliver
description: Refine a release with the owner, then implement, review, test, merge and publish it with one background workflow. Use when the owner says to start or continue a release or a wave.
---

# Deliver a release

## 1. Refine (with the owner, before anything is built)
- Open release: `gh api repos/{owner}/{repo}/milestones`; take the oldest unless the owner names one.
- List its issues with priority, status and blockers. Show what runs, what does not and why.
- Unclear "Done when", open choices, `type/decision`: ask with the question tool; write the answers into the issue body, builders read only that (`decide` skill for decisions).
- Ready issues get `status/ready`. Nothing else runs. The whole release refined: comment "Refined: ready to build" on its tracking issue, or on the milestone's description when there is none.

## 2. Plan run
`Workflow({ scriptPath: "<pluginRoot>/workflows/deliver.js", args: { ...<.claude/way.json>, milestone, pluginRoot, evidence, verify, dryRun: true } })`
- `evidence`: absolute folder outside the repository, one per release (`~/moderato-releases/<version>`).
- `verify`: earlier issues still on `status/implemented` that nobody tested; `[]` when none.
- `passed`: issues the tester passed in an earlier run of this release (`status/tested`) that no later fix touched; they are not tested again and close with the release.
- Show the waves; wait for the owner's go, unless the owner already gave it for this release.

## 3. Run
Same call with `dryRun: false`, in the background.
- Watch `<evidence>/progress.log` with Monitor; send each line as one push notification. Format: "<release> (<theme>) - Doing: <what it does for a user>". No issue numbers, no detail.
- Released: "Released <version> (<theme>). Next: <theme>". Stuck or red gates: say what and what is needed.
- Stopped or out of usage: resume with `resumeFromRunId`; unfinished work stays on `fix/<issue>`.
- The tester reports a failure on the issue itself and sets it back to `status/ready`: run again until everything passes. The run tests again whatever is merged but still open.
- An issue reported not-tested has no bug: solve the reason first (missing SQL Server, port in use).
- Stable releases and decisions stay the owner's.

## 4. Show it
Add the release to the release page (`release-page/README.md`) from the workflow's result. Only what ran; failed and untested items are listed as such.
