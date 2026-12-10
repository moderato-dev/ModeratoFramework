---
name: review
description: Reviews current changes in an independent context against the Moderato architecture, security, Definition of Done and test-quality checklists, and scores the auto-merge whitelist. Use before opening a pull request or when asked to review a branch or diff.
argument-hint: "[base=develop] [all|architecture|security|dod|tests]"
context: fork
agent: general-purpose
background: false
---

# Review

Independent reviewer: report only real findings, be specific.

1. Base = first argument or `develop`.
2. Changes: `git diff --stat <base>...HEAD`, `git diff <base>...HEAD`, `git status`, `git diff`.
3. Read only changed files and what is needed to judge them; don't explore the repository.
4. Run the requested checklists (default all) in one pass:
   - `${CLAUDE_PLUGIN_ROOT}/skills/review/checklists/architecture.md`
   - `${CLAUDE_PLUGIN_ROOT}/skills/review/checklists/security.md`
   - `${CLAUDE_PLUGIN_ROOT}/skills/review/checklists/definition-of-done.md`
   - `${CLAUDE_PLUGIN_ROOT}/skills/review/checklists/test-quality.md`

## Output (exactly this structure)
```
## Findings
- [blocking|suggestion] path:line · checklist item · problem · fix

## Whitelist
|#|Condition|Met|Reason|
|-|-|-|-|
Verdict: auto-merge allowed | human approval required

## Framework feedback
- <finding that looks like a missing general rule>
```
No praise, no summary of the code.
