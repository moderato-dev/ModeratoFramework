# Review lessons

Findings reviewers raised more than once. Self-check before every push. Reviewers: add a line when a finding is likely to recur.

## Code (house rules)
- Every mutation renders its `error` (`FormProblem`), buttons and dialogs too; no `void x.mutateAsync()` (lint `moderato/shown-mutation-error`). Found: #289, #388.
- Frontend file ≤ 150 lines, one component per file named by its UI kind (`…Form`, `…Dialog`); split, never `eslint-disable` (lint `max-lines`, `moderato/one-component`). Found: #294, #391.
- Tests of features and apps select by `testId`, never by translated text (`*ByText`, `*ByLabelText`, a button's name); assert the text (lint `moderato/test-id-query`). Found: #286, #392.
- Comments: none by default; only a constraint, invariant or workaround, ≤ 2 lines; XML docs only on `*.Application.Contracts` (MOD0904, MOD0905); packages: docs on public API only, ≤ 5 lines (`comments.test.mjs`). Found: #288, #397, #394.
- `ThrowIfNull` only at the edge (endpoints, message/job input, external clients), never in application or domain code (MOD0505). Found: #218, #397.
- Mapping in one `<Aggregate>Mappings.cs`, not in handlers or endpoints (MOD0506). Found: #397.
- Frontend numbers have a name (`const MAX_ROWS = 50`); only -1, 0, 1, 2 and array indexes stand bare, tests and stories are exempt (lint `@typescript-eslint/no-magic-numbers`). Found: #380.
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
- Tests: judge whether they are good, not the order of commits. A bug fix shows once that its test fails without the fix (one line on the issue). Rule: `dotnet-testing`, "When a test is needed". Found: #409, #462.
- Never force-push: rebased work goes to a new `<branch>-rebased`. Found: #211.
- Owner decision needed → `status:blocked` + one comment with options, before building. Found: #208, #210.
- Disk is ~60 GB: delete worktree build output before returning.
