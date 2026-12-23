# Review lessons

Findings reviewers raised more than once. Self-check before every push. Reviewers: add a line when a finding is likely to recur.

## Code (house rules)
- Every mutation renders its `error` (`FormProblem`), buttons and dialogs too; no `void x.mutateAsync()` (lint `moderato/shown-mutation-error`). Found: #289, #388.
- `if` → statement on its own line. Found: #216, #207.
- Blank line after a guard block. Found: #207.
- Primary constructor (record: from 4 parameters): one parameter per line, `)` on its own line. Found: #208, #211.

## Completeness
- A new convention test or rule → add it to EVERY module (Banking, each Ticketing module, module template). Found: #211.
- Every "Done when" item met, or blocked with a comment. Never a stub that ships a framework gap to consumers. Found: #210 (E2E `--full` stub in the app template).
- Changing a shared type (e.g. the request principal) → run the tests of every package that uses it. Found: #211 (BFF session claims).
- A new project of a module, tests included → inside the module's folder (`src/dotnet/Modules/<Module>/`; apps `src/<Module>/`); a glob over `src/` leaves out `*Tests`. Found: #409.

## Gates
- Run `node --test "scripts/tests/*.test.mjs"` when names, scripts or registrations change. Found: #210 (registration-names).
- Skill references max 150 lines, also after merging with another branch. Found: #217.
- Report anything that did not run as not run.

## Process
- Failing test first must be visible: commit the red test before the implementation, or record the red run in the issue when it happens. Found: #409.
- Never force-push: rebased work goes to a new `<branch>-rebased`. Found: #211.
- Owner decision needed → `status/blocked` + one comment with options, before building. Found: #208, #210.
- Disk is ~60 GB: delete worktree build output before returning.
