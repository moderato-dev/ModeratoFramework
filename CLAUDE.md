# Moderato (framework repository)

Framework for .NET 11 / React / Azure apps. Goal and what each part is for: `README.md` (Goal). Read it, `docs/adr/`, `src/README.md`.
Load the own plugins while working here: `claude --plugin-dir ./claude/plugins`.

## Build order
1. Foundation: `Moderato.Sdk`, `Moderato.Analyzers`, `Results`, `Ids` (+generator), `Domain`, `Contracts`, then the other packages (`src/README.md`).
2. Templates: `dotnet new moderato-app`, `moderato-module`, `moderato-feature`.
3. Banking sample built with the templates and packages: proves both in practice.

## Commands
```bash
dotnet build Moderato.slnx                # 0 warnings: warnings are errors
dotnet test --solution Moderato.slnx      # Microsoft.Testing.Platform (global.json)
node scripts/pack-smoke.mjs               # pack locally + build a consumer of the packed SDK; gate for package changes
node scripts/template-smoke.mjs           # slow: pack, install templates in an isolated hive, generate app + module + feature, build, test; gate for template changes
node scripts/new-package.mjs <Name>       # new package skeleton (src/README.md)
node scripts/docs-check.mjs               # also runs sync-version --check and build-llms-txt --check
node --test "scripts/tests/*.test.mjs"    # script tests
```

## Rules
- TDD always: failing test first. Tests are the living documentation: class + test names read as a specification.
- Follow the plugins' conventions; this repo eats its own cooking.
- One version for everything: change `version.json`, run `node scripts/sync-version.mjs`; CI runs `--check`.
- Conventional Commits; ADR for every framework decision (`write-adr` skill).
- Docs: one home per fact (`docs/README.md`), same PR as the code, short (bullets, compact tables, snippets). Run `node scripts/docs-check.mjs` before committing.
- PR title = changelog line; breaking → `!` + upgrade guide.
- A change to a convention updates: the skill reference, the checklist, the example, and (if enforceable) an analyzer or convention test.
