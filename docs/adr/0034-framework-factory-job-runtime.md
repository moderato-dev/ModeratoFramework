# ADR-0034: Factory job runtime

Proposed · framework · 2026-12-16

## In short
- Factory runs execute in **ACA Sandboxes**: one microVM per run (4 vCPU / 8 GiB), deleted at the end.
- Why: ACA Jobs allow no privileged containers (no Docker) and share a kernel; a sandbox has its own kernel and a running Docker daemon (measured, #97).
- Tests run as on a developer machine: Testcontainers SQL Server, Service Bus emulator, compose in the sandbox's Docker.
- Egress `Default Deny` with an allow list; the Anthropic key and GitHub token are injected by the egress proxy, never visible to the agent.
- Disk image built from `.devcontainer/Dockerfile`, pulled from an in-region ACR; create to first exec 1.2–2.2 s (measured).
- Same Consumption price as ACA Jobs (≈ $0.60/h per run); only image storage is extra.
- Rejected: ACA Jobs, AKS + Kata (a cluster to run), GitHub larger runners (no egress control); VM per run is the fallback.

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
|ACA Sandbox XL (4 / 8, same Consumption rates)|Yes (measured: `dockerd` runs in `azure-dev`)|microVM|Per sandbox: host rules, `Default Deny`, decision log (measured)|Proxy injects headers from group secret (measured) or managed identity; process never sees them|1.2–2.2 s create to first exec (measured)|Low; CLI is `1.0.0-preview.5`|$15 / $181 + image storage (hot $0.14/GiB-month)|
|Ephemeral VM per run (D4ads_v6, 4 / 16, $0.276/h, +5 min boot)|Yes|VM|NSG + firewall|Managed identity + Key Vault; process can read them|1–3 min (estimate)|Medium: image, create/delete, leak cleanup|$8 / $87 (Spot: $2 / $18, can be evicted)|
|AKS + Kata (system node 24/7 + autoscaled Kata nodes)|Yes, privileged inside the Kata VM|microVM|Network policy + firewall|Workload identity; process can read them|Seconds when a node is warm, minutes to scale|High: a cluster|≈ $31 / ≈ $110 (estimate)|
|GitHub larger runner (4-core, $0.012/min)|Yes|VM|None on hosted runners|Actions secrets; process can read them|Queue, seconds to minutes|Low; Factory tied to Actions|$18 / $216|

### Spike 2026-12-16 (#97)
First run blocked (Contributor could not assign the data-plane role). Second run: personal Visual Studio subscription, `westeurope`, `azure-dev` disk, 2 vCPU / 4 GiB, `aca` `1.0.0-preview.5`.

|Step|Result|
|-|-|
|Region|Fact: control and data plane work in `westeurope`, although the CLI warns it is "not a known supported region"|
|Sandbox group + `Data Owner` role|Fact: 5 s; the CLI assigns the role itself when the caller has `roleAssignments/write`|
|(a) Docker|Fact: Docker 29.10 daemon already running (runc, cgroup v2, overlayfs, kernel 6.12, root); `docker run hello-world` ≈ 1.5 s|
|(b) SQL Server container|Fact: `mssql/server:2022-latest` pull 9 s, accepting queries 5 s later, port 1433 reachable from the sandbox; 620 MiB RAM|
|(c) Service Bus emulator|Fact: next to that SQL Server, healthy (`:5300/health`) 7 s after start, AMQP 5672 open; 150 MiB|
|(d) Startup|Fact: create 1.2 s, create + first exec 1.9 s (`azure-dev`), 2.2 s (own 1.9 GB image); stop 5.7 s, resume 1.3 s (cold boot)|
|(d) Egress|Fact: open by default. `--egress-default Deny` + `host:Allow` rules: allowed hosts 200, others 403 (also `docker pull` from `mcr.microsoft.com`); `egress apply` changes a running sandbox in 0.6 s; TLS inspection `Full` with the proxy CA trusted in the VM|
|(d) Secrets|Fact: a `Transform` rule with `secretRef` set the header on the outgoing request; the value was in neither the environment nor files in the sandbox|
|(e) Own image|Fact: `az acr import` of `dotnet/sdk:10.0` into a Basic ACR, `aca sandboxgroup disk create --image <acr>/… --identity system` (AcrPull for the group identity): 1.9 GB disk in 22 s. The proxy CA is injected into the own image; `dotnet add package` restored through `Deny` + `api.nuget.org:Allow`|
|(f) Billing|Meters: `Standard vCPU/Memory Active Usage` ($0.000034/vCPU-s, $0.000004/GiB-s, westeurope), `Sandboxes Hot/Cold Storage`. Spike ≈ 10 sandbox-minutes + ACR for 15 min: < $0.10|
|Not verified|Our 3.3 GB image (size limit undocumented); compose + Keycloak; Testcontainers from .NET; whether the sandbox process can get a token for the group's managed identity (`IDENTITY_HEADER` is set in the VM); concurrency quota|
|Cleanup|Resource group deleted, `az group exists` false|

## Decision
- Runtime: **ACA Sandboxes** for every tier, Docker included. One sandbox per run (4 vCPU / 8 GiB), deleted at the end.
- Disk image built from the repo's `.devcontainer/Dockerfile` (ADR-0017), pulled from an in-region ACR by the group's managed identity. That identity gets `AcrPull` only until the token question is settled.
- Tests run as on a developer machine: Testcontainers SQL Server, the Service Bus emulator, Keycloak and compose in the sandbox's Docker.
- Egress: `Default Deny` per sandbox; allow `api.nuget.org`, `*.nuget.org`, `registry.npmjs.org`, `github.com`, `*.githubusercontent.com`, `api.anthropic.com`, `mcr.microsoft.com`, `*.data.mcr.microsoft.com`. The Anthropic key and GitHub token are injected by `Transform` rules from group secrets, never as environment variables.
- Region `westeurope`; fallback `swedencentral` (on the CLI's list).
- ACA Jobs are not used for the Factory. VM per run is the fallback only if a Docker workload fails in a sandbox.

## Rejected
|Alternative|Why|
|-|-|
|ACA Jobs|No Docker, no own kernel for AI-generated code, secrets readable by the process and anyone who can start a job|
|AKS + Kata|Same isolation as Sandboxes, but a cluster to run and a 24/7 system node|
|GitHub larger runners|No egress control on hosted runners, secrets visible to the agent, most expensive at B|
|VM per run|Slower start, more to operate, secrets readable by the process; Docker works in a sandbox (spike)|

## Consequences
- The Factory needs Owner or User Access Administrator once per sandbox group (data-plane role).
- No Docker-free test tier, no real Service Bus namespace per run, no fake OIDC provider: the Factory runs the same tests as a developer.
- Image size and Docker pull time count per run; pre-pull test images into the disk image, or snapshot a warm sandbox.
- Costs are the same as ACA Jobs per vCPU-second; custom image storage is the only extra.
- Pricing and scaling: ADR-0035.
- ADR-0017's job sizing stays valid; its "no Docker in ACA" premise does not apply to Sandboxes.
