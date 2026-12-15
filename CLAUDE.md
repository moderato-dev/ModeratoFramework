# Moderato (framework repository)

Framework for .NET 11 / React / Azure apps. Goal and what each part is for: `README.md` (Goal). Read it, `docs/adr/`, `src/README.md`.
Load the own plugins while working here: `claude --plugin-dir ./claude/plugins`.

## Workflow
- Backlog: GitHub Issues of this repo. Milestones `M1 Baseline green` → `M2 Sync and docs` → `M3 Decisions applied` → `M4 Ready for the first app` → `Later`; labels `area/*`, `type/*`, `adr/NNNN`. Work the lowest open milestone first: `gh issue list --milestone "M1 Baseline green"`.
- One issue = one closed step. Until the first PR to `main`, work on `feature/framework-build-out`; reference the issue in each commit (`#12`) and close it when done.
- Issue title = PR title = changelog line (Conventional Commits).
- Open choice → `type/decision` issue; it closes when the ADR is merged (`write-adr` skill). ADRs live in `docs/adr/`, never only in an issue.
- Anything found along the way (gap, bug, idea) → new issue from a template (work item, decision, gap). Never hide a framework gap with a workaround in a sample.
- Report what did not run as "not run"; never reuse results from before a change.

## Commands
```bash
dotnet build Moderato.slnx                # 0 warnings: warnings are errors
dotnet test --solution Moderato.slnx      # Microsoft.Testing.Platform (global.json)
dotnet test --solution Moderato.slnx -p:ModeratoSlowTests=true   # + SQL Server tests (MODERATO_TEST_SQL, else Testcontainers)
dotnet test --project tests/Moderato.Messaging.AzureServiceBus.Tests -p:ModeratoServiceBusTests=true   # + Service Bus emulator (Docker host only)
node scripts/pack-smoke.mjs               # pack locally + build a consumer of the packed SDK; gate for package changes
node scripts/template-smoke.mjs           # slow: pack, install templates in an isolated hive, generate app + module + feature, build, test; gate for template changes
node scripts/new-package.mjs <Name>       # new package skeleton (src/README.md)
dotnet format whitespace Moderato.slnx --verify-no-changes   # CI check; drop --verify-no-changes to fix
pnpm format:check                         # Prettier for src/js (pnpm format to fix)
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
