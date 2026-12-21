---
name: write-adr
description: Writes an Architecture Decision Record in the Moderato format and updates the index. Use when a significant technical choice is made or changed, or when asked to document a decision.
argument-hint: "<short title>"
---

# Write an ADR

1. Unsure between options (library, pattern): research first, then a short ADR with the options in Rejected. Read `docs/adr/README.md` for the next number; check whether an ADR is superseded (set its status, never delete).
2. File `docs/adr/<nr>-<category>-<title>.md`; categories: backend, frontend, infra, security, testing, process, framework.
3. Use exactly:
```markdown
# ADR-XXXX: <Title>

<Status> · <category> · <YYYY-MM-DD>

## Context
- …
## Decision
- …
## Rejected
|Alternative|Why|
|-|-|
## Consequences
- …
```
4. Bullets, not prose; the decision is a rule someone can follow.
5. Add a row to the index. Ask the user before setting `Accepted`.
