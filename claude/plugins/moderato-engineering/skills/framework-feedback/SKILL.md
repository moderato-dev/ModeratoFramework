---
name: framework-feedback
description: Classifies review feedback, a user correction or an automated structured finding and proposes where it belongs - code fix only, project rule, or Moderato framework rule. Use after resolving a review comment so the same remark does not return.
argument-hint: "<feedback | structured payload>"
disable-model-invocation: true
---

# Framework feedback

1. Classify:
|Type|Action|
|-|-|
|Specific to this case|Fix code only|
|Project rule|Change project `CLAUDE.md` or `.claude/rules/`|
|Framework rule|Change Moderato: check, analyzer, skill reference, checklist or ADR|
|Unjustified review comment|Clarify the checklist/skill that caused it|
2. Prefer deterministic enforcement: convention test / analyzer / hook > skill text > nothing.
3. Propose a concrete diff against the right file, one line of why; for Moderato, name the target version.
4. Change nothing before the user confirms.

## Structured input (automated sources)
The argument is a person's text or one fenced `json` block (the same block goes into a `gap` issue, `.github/ISSUE_TEMPLATE/gap.md`):

|Field|Required|Value|
|-|-|-|
|`kind`|yes|`failed-gate`, `retries`, `skill-over-token-budget` or `guessed-convention`|
|`skill`|yes|`{ "name": "...", "version": "..." }`; `null` for `guessed-convention` when no skill covered the case|
|`evidence`|yes|A few lines: command and failing output, retry count, token count against budget, or the guess. No client data, secrets or app code|
|`context`|no|Flat object of short strings with only the keys `gate`, `stack`, `runId`; no app data|

```json
{
  "kind": "failed-gate",
  "skill": { "name": "new-feature", "version": "0.0.0-dev" },
  "evidence": "dotnet build -p:ModeratoStrictAnalysis=true: MOD0201 on the generated handler after following the skill",
  "context": { "gate": "build", "stack": "dotnet" }
}
```
Classify as above (the kind is a hint, not a verdict). A payload without `evidence`, or with client data, is rejected: ask the sender to fix it.
