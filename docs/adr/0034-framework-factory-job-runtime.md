# ADR-0034: Factory job runtime

Proposed · framework · 2026-12-16

## Context
- ModeratoFactory runs headless AI coding agents that build and test an app from a spec: ephemeral jobs running AI-generated code with an Anthropic key, a GitHub token and package feeds.
- ADR-0017 assumed ACA Jobs. ACA does not allow privileged containers (learn.microsoft.com/azure/container-apps/containers, Limitations), so there is no Docker daemon: no Testcontainers, Service Bus emulator, Keycloak or compose. No VM boundary per job is documented (containers share a kernel), and anyone who can start a job can read its secrets.
- ACA Sandboxes (GA 2026-09): a microVM per sandbox (own kernel), tiers up to 16 vCPU / 32 GiB / 320 GiB disk, custom OCI images as disk images, an egress proxy outside the VM (host rules, credential injection, audit), VNet, snapshots.
- Requirements: Docker for the E2E tier (ADR-0017 test tiers), a hypervisor boundary around AI-generated code, deny-by-default egress, secrets the agent cannot read back, fast start, little to operate, low cost.

### Options
Cost per week, West Europe retail prices (Azure retail price API and GitHub pricing, 2026-12-16, USD), 4-vCPU class per run. A = 50 runs × 30 min (25 h), B = 200 runs × 90 min (300 h).

|Option|Docker|Isolation|Egress control|Secrets|Startup|Ops|Cost A / B|
|-|-|-|-|-|-|-|-|
|ACA Job (4 vCPU / 8 GiB, $0.605/h)|No (docs)|Container, shared kernel|VNet + firewall, per environment|`secretRef` env: process and job starter can read them|Image pull (≈ 924 MB) on every run, not measured|Low|$15 / $181|
|ACA Sandbox XL (4 / 8, same Consumption rates)|Not verified (`azure-dev` lists Docker)|microVM|Per sandbox: host rules, `Default Deny` opt-in, audit log|Proxy injects headers from group secret or managed identity; process never sees them|"Sub-second" from cached image (claim, not measured)|Low; CLI is `1.0.0-preview.5`|$15 / $181 + image storage (hot $0.14/GiB-month)|
|Ephemeral VM per run (D4ads_v6, 4 / 16, $0.276/h, +5 min boot)|Yes|VM|NSG + firewall|Managed identity + Key Vault; process can read them|1–3 min (estimate)|Medium: image, create/delete, leak cleanup|$8 / $87 (Spot: $2 / $18, can be evicted)|
|AKS + Kata (system node 24/7 + autoscaled Kata nodes)|Yes, privileged inside the Kata VM|microVM|Network policy + firewall|Workload identity; process can read them|Seconds when a node is warm, minutes to scale|High: a cluster|≈ $31 / ≈ $110 (estimate)|
|GitHub larger runner (4-core, $0.012/min)|Yes|VM|None on hosted runners|Actions secrets; process can read them|Queue, seconds to minutes|Low; Factory tied to Actions|$18 / $216|

### Spike 2026-12-16 (#97)
|Step|Result|
|-|-|
|`aca` CLI installed (`1.0.0-preview.5`)|Fact|
|`aca sandboxgroup create` in westeurope|Fact: ARM created it in 7 s, although the CLI warns westeurope is "not a known supported region"|
|Public disk images|Fact: `azure-dev`, `claude`, `copilot`, `ubuntu`, `dotnet-10`, `node-22/24`, `python-3.11–3.14`, `nginx` are Ready|
|Data plane (create sandbox, exec)|**Blocked**: needs the role `Container Apps SandboxGroup Data Owner`; the CLI's automatic assignment got 403 because Contributor lacks `Microsoft.Authorization/roleAssignments/write`|
|(a) `dockerd`, (b) SQL Server container, (c) Service Bus emulator|Not verified|
|(d) startup, egress|Not measured. Docs: no policy = unrestricted egress; `--egress-default Deny` + `--egress-rule host:Allow`; `Transform` rules inject `Authorization` from a group secret or managed identity; built-in credential type `anthropic-claude` for the `claude` disk|
|(e) own image|Docs: `aca sandboxgroup disk create --image <registry>/<image>` converts any OCI image; registry auth by token or managed identity. Size limit and whether full inspection needs a proxy CA in the image: not documented|
|(f) billing|Nothing billable ran (sandbox group only). Meters: Consumption vCPU/GiB-seconds ("same pay-per-second pricing"); `Sandboxes Hot Storage` $0.1428 and `Cold Storage` $0.024 per GiB-month|
|Cleanup|Resource group deleted|

## Decision
- To be confirmed by a second spike once the data-plane role exists.
- Default runtime: **ACA Sandboxes**, Docker-free. Disk image built from the repo's `.devcontainer/Dockerfile` (SQL Server in the image, ADR-0017), pulled from an in-region ACR by managed identity.
- Egress: `Default Deny` per sandbox; allow `api.nuget.org`, `*.nuget.org`, `registry.npmjs.org`, `github.com`, `*.githubusercontent.com`, `api.anthropic.com`, `mcr.microsoft.com`. The Anthropic key and GitHub token are injected by `Transform` rules, never as environment variables.
- Docker-free test tier: SQL Server in the image; a real Service Bus namespace per run instead of the emulator; a fake OIDC provider instead of Keycloak; image builds by ACR Tasks.
- Docker tier (E2E with compose, Playwright against Keycloak): one ephemeral VM per run (D4ads_v6) until a spike shows `dockerd` runs inside a sandbox; then fold it into the sandbox.
- ACA Jobs are not used for the Factory.

## Rejected
|Alternative|Why|
|-|-|
|ACA Jobs|No Docker, no own kernel for AI-generated code, secrets readable by the process and anyone who can start a job|
|AKS + Kata|Same isolation as Sandboxes, but a cluster to run and a 24/7 system node|
|GitHub larger runners|No egress control on hosted runners, secrets visible to the agent, most expensive at B|
|VM per run as default|Slower start, more to operate, secrets readable by the process; kept only for the Docker tier|

## Consequences
- To re-run the spike, someone with Owner or User Access Administrator assigns `Container Apps SandboxGroup Data Owner` on the spike resource group, then (a)–(f) from #97.
- West Europe availability for the data plane is not confirmed (CLI region list); fallback region: `northeurope` or `swedencentral`.
- New work: Service Bus namespace per run, fake OIDC provider, ACR Tasks image build, egress allowlist kept with the image.
- Costs are the same as ACA Jobs per vCPU-second; custom image storage is the only extra.
- ADR-0017's job sizing and "no Docker" premise stay valid for the default tier.
