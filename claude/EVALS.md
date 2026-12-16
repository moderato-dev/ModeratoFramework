# Skill evaluations

Token cost per story is the maintainability metric of the framework (#12). Each eval in [`evals.json`](evals.json) is one story prompt for one skill, run headless in a fresh copy of `samples/Ticketing` with the plugins (and without them for `--compare`). An appended system prompt tells the agent nobody answers: assume, implement, build and test (a question instead of code fails). The copy links the repo's local feeds, so pack first (`node scripts/pack-local.mjs`, `pack-local-js.mjs`); CI does. Extend it when a skill changes.

## An eval
|Field|What|
|-|-|
|`id`, `skill`, `prompt`|The story; a prompt may be a slash command|
|`expect`|What a reviewer looks for (human judgment)|
|`checks`|Deterministic verdict: each regex must match (`absent`: must not match) the `added` diff lines (new file paths as `+++ b/...`) or the final `result` text; `why` is the failure text|
|`maxTurns`|Optional; default 80 (a story with tests and a build needs more than 40). A run that hits it fails on `run stopped`, its diff still checked|

The checks are a cheap proxy, not the review: read the diffs in the artifact before acting on a pass.

## Running
- CI: `.github/workflows/evals.yml`, on dispatch only (`only`, `compare`, `max_runs`): once after a batch of skill/template changes (the affected evals), all evals before a release, and when trying another model (`EVALS_MODEL`); never on a schedule (a story costs ~5.8M tokens). Runs on the owner's subscription (`CLAUDE_CODE_OAUTH_TOKEN`). Optional repo variable `EVALS_MODEL`.
- Locally (uses your login): `node scripts/evals.mjs --only <id>`; `--dry-run` lists the runs without calling Claude.
- Cap: a run refuses a selection above `max_runs` (default 12, hard maximum 24); the workflow refuses to start after `EVALS_RUNS_PER_WEEK` (default 2) successful runs in 7 days. Subscription limits are shared with the owner's own work.

## Report
Job summary and artifact `evals-<n>` (90 days): `evals-report.json` (per run: verdict, tokens input/output/cache write/cache read/total, list-price cost, duration, turns, models; plus Claude Code version and commit), the raw JSON output and the diff per run. A failing eval does not fail the workflow; no output at all (login, CLI) does.
