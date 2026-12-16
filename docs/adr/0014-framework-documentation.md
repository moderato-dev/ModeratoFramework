# ADR-0014: Documentation

Accepted · framework · 2026-12-08

## Context
- Docs must stay correct, be fast to read and navigate for people and AI, and cost as few tokens as possible.
- Duplicated docs drift.

## Decision
- **One home per fact**; everything else links to it. Homes: [docs/README.md](../README.md#where-to-document-what).
- Docs and framework code live in this repo and change in the **same PR**; part of the Definition of Done.
- Code in the Banking reference application (`tests/Banking`, built with the packages and proven by the templates) is the truth; code blocks in docs are injected from its regions (`scripts/snippets.mjs`; docs-check fails on drift). The Ticketing sample (`samples/Ticketing`, built later with the templates and the plugins) is a second consumer, not a source of snippets.
- Style: bullets, numbered steps, compact tables, short snippets, links; no prose the reader doesn't need. Limits: SKILL.md ≤ 60 lines, reference ≤ 150 (contents line above 100).
- Channels, all from the same markdown and the same (lockstep) version:
|Channel|Status|
|-|-|
|Claude Code skills (plugin)|Now|
|Package README in nupkg/npm, packed from the plugin file|Now|
|`llms.txt` index, generated|Now|
|Versioned docs website (Starlight, ADR-0016)|Next|
|Remote MCP serving the docs per version (ADR-0016)|Next|

## Rejected
|Alternative|Why|
|-|-|
|Separate docs repo/wiki|Drifts from code and versions|
|Hand-written API docs|XML doc comments + IntelliSense already do it|

## Consequences
- `scripts/docs-check.mjs` checks links, sizes, ADR index, `llms.txt`.
