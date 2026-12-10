---
name: framework-feedback
description: Classifies review feedback or a user correction and proposes where it belongs - code fix only, project rule, or Moderato framework rule. Use after resolving a review comment so the same remark does not return.
argument-hint: "<feedback>"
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
