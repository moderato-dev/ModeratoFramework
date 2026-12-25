---
name: packages
description: Explains which Moderato NuGet packages exist, which layer may use them and how to install, adopt and configure each one. Use when adding, choosing or configuring a Moderato package, or when a project file references Moderato.*.
---

# Moderato packages

- Overview, dependencies and layer packages: [overview.md](references/overview.md).
- Per package (install · adopt · configure): `references/<Package>.md`, e.g. [Moderato.Sdk.md](references/Moderato.Sdk.md). The same file is the package README in the nupkg.
- Which `using`: the namespace is the package name; exceptions in [overview.md](references/overview.md#namespaces).
- Template for a new package doc: [_template.md](references/_template.md).

## Rules
1. Domain and Domain.Shared: only BCL-only packages (`Results`, `StronglyTypedValues`, `Domain`).
2. Prefer the `Moderato.Layer.*` package of the project's layer; switch to parts only when needed.
3. Never set `Moderato.*` versions in a project; they come from `Moderato.Sdk`.
