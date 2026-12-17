---
name: upgrade
description: Upgrades a project to a newer Moderato version by applying code fixes and the upgrade guides of every version in between. Use when asked to upgrade Moderato, bump the framework version or fix breaking changes after an upgrade.
argument-hint: "<target version>"
disable-model-invocation: true
---

# Upgrade Moderato

1. Current version: `global.json` → `msbuild-sdks.Moderato.Sdk`. Target: argument.
2. Read every guide in `${CLAUDE_PLUGIN_ROOT}/skills/upgrade/versions/` with current < version ≤ target, oldest first. No guide = no breaking changes.
3. Bump all at once: `global.json`, `@moderato-dev/*` in `package.json`, plugin version in `.claude/settings.json`.
4. Per guide, in order:
   1. Run its automatic steps (code fixes: `dotnet format analyzers --diagnostics <ids>`).
   2. Apply its manual steps.
   3. `dotnet build` and `dotnet test` → must pass before the next guide.
5. Report: versions passed, changes made, anything left to the user.
