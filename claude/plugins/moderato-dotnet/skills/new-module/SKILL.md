---
name: new-module
description: Scaffolds a new module in a Moderato modular monolith. Use when asked to add a business domain or module.
argument-hint: "<ModuleName>"
disable-model-invocation: true
---

# New module

1. `dotnet new moderato-module --name <Module>` (projects + references + test projects).
   Template missing? Create them by hand from `${CLAUDE_PLUGIN_ROOT}/skills/dotnet-backend/references/architecture.md` and tell the user.
2. Register in the host: `builder.AddModule<<Module>Module>()`.
3. Schema name (camelCase) + first migration.
4. Permissions, base translation file, AsyncAPI document.
5. `dotnet build` passes; ADR if the module introduces a new architectural choice.
