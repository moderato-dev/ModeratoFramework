# ADR-0010: Whitelist auto-merge

Accepted · process · 2026-12-07

## Context
- AI writes more code than humans can review deeply. A blacklist fails open when a category is forgotten.

## Decision
- Default: human approval. Auto-merge only if **all** hold:
  1. One module, under agreed size.
  2. No contracts, auth, migrations, Bicep, pipelines, framework files.
  3. No new package, no major upgrade.
  4. Known type: patch update, bugfix with red-then-green test, small change on an existing pattern.
  5. All checks and smoke tests green, all comments resolved.
  6. Chromatic approved if UI changed.
- Big features and core domain logic: always human. The whitelist grows over time.

## Consequences
- Every PR gets a whitelist score. Open AI comments block merging; wrong feedback → framework change.
