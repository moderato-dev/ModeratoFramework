---
name: azure-bicep
description: Applies Moderato Azure conventions - hosting profiles, Bicep with Azure Verified Modules, CAF naming, Key Vault and managed identities, CI/CD, alerts, local devcontainer and compose setup. Use when writing or reviewing Bicep, pipeline YAML or Azure resource choices.
paths:
  - "**/*.bicep"
  - "**/*.bicepparam"
  - "**/*pipeline*.yml"
  - ".github/workflows/*.yml"
---

# Moderato Azure

## Rules
1. Only Bicep; no portal changes.
2. Pick a hosting profile ([hosting.md](references/hosting.md)).
3. No secrets in code or pipelines: Key Vault, user-assigned managed identities, App Configuration.
4. Environments from day one: `dev`, `tst`, `acc`, `prd`.
5. CAF naming, environment as postfix ([naming.md](references/naming.md)).
6. Alerts and dashboard as code.
7. Azure Verified Modules as building blocks (experiment); our templates add naming and environments.

## References
|Need|File|
|-|-|
|Profiles, devcontainer and compose|[hosting.md](references/hosting.md)|
|Naming|[naming.md](references/naming.md)|
|Security, config, headers|[security-config.md](references/security-config.md)|
|Bicep, pipelines, monitoring, releases|[delivery.md](references/delivery.md)|
