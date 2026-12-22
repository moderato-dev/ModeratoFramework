---
name: deliver
description: Refine a release with the owner, then implement, review, merge and publish it with one background workflow. Use when the owner says to start or continue a release or a wave.
---

# Deliver a release

## 1. Refine (with the owner, before anything is built)
- Open release: `gh api repos/{owner}/{repo}/milestones`; take the oldest unless the owner names one.
- List its issues with priority, status and blockers. Show what runs, what does not and why.
- Unclear "Done when", open choices, `type/decision`: ask with the question tool; write the answers into the issues (`decide` skill for decisions).
- Ready issues get `status/ready`. Nothing else runs.

## 2. Plan run
`Workflow({ scriptPath: "${CLAUDE_PLUGIN_ROOT}/workflows/deliver.js", args: { ...<.claude/way.json>, milestone, pluginRoot: "${CLAUDE_PLUGIN_ROOT}", dryRun: true } })`
Show the waves; wait for the owner's go.

## 3. Run
Same call with `dryRun: false`. It runs in the background and ends with: merged, not merged, gates, published version, probe.
- Stopped or out of usage: resume with `resumeFromRunId`; unfinished work stays on `fix/<issue>`.
- Stable releases and decisions stay the owner's.
