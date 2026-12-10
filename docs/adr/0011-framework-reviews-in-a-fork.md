# ADR-0011: Reviews in a fork

Experiment · framework · 2026-12-07

## Context
- Reviews should be independent of the writing session. A `context: fork` skill starts without history and gathers context itself; four reviewers = four times.

## Decision
- One `review` skill (`context: fork`): reads the diff, runs architecture, security, DoD and test-quality checklists in one pass.
- Checklists also usable inline. PR platform integration (Azure DevOps / GitHub) stays outside the skill.

## Consequences
- Measure quality vs cost and speed; adjust (separate agents, cheaper model, smaller scope).
