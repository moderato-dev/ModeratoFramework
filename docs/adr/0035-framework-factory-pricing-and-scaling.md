# ADR-0035: Factory pricing and scaling

Proposed · framework · 2026-12-16

## In short
- **Consumption billing only.** Dedicated profiles never break even: Sandboxes are not billed on them and bursty runs stay far below ≈ 74 % utilisation.
- Run cost ≈ $0.60/h (4 / 8). Per month incl. the ≈ $45 control plane: low ≈ $90–310, medium ≈ $290–900, high ≈ $1,340–4,040. The Anthropic API comes on top and dominates.
- Idle (everything scaled to 0) ≈ $5–15/month.
- Sandboxes do not autoscale from a queue, so an own **dispatcher** (ACA app, KEDA on the Service Bus queue `factory-runs`, 0..2 replicas) creates them.
- Caps in the database: global `MaxConcurrentRuns` (5, ≥ 10 before high load) and 2 per tenant, round-robin over tenants; the 300-core quota is only a backstop.
- Every sandbox has a hard deadline; a reconciler deletes leaked ones; one retry from a fresh sandbox.
- Maintenance jobs without AI use plain event-driven ACA Jobs. Self-hosting uses the same Bicep.

> Applies to the future ModeratoFactory repository (multitenant SaaS, self-hosting option); moves there when it exists. Builds on ADR-0034 (runtime: ACA Sandboxes).

## Context
- One sandbox per run (ADR-0034), 4 vCPU / 8 GiB (variant 2 / 4), 30–90 min. Load: low 50, medium 200, high 1000 runs/week (× 4.33 per month). Plus an always-on control plane (small API + dispatcher). Tenants must not starve each other; idle must cost ≈ 0; customers can deploy the same Bicep in their own subscription.
- Prices: Azure retail price API, `serviceName eq 'Azure Container Apps' and armRegionName eq 'westeurope'`, 2026-12-16, USD, list prices (savings plan prices from `api-version=2023-01-01-preview`).

### Price meters (westeurope)
|Meter|Price|Note|
|-|-|-|
|Standard vCPU Active / Idle|$0.000034 / $0.000004 per vCPU-s|Consumption; Sandboxes bill on the active meters (spike, #97)|
|Standard Memory Active / Idle|$0.000004 / $0.000004 per GiB-s|Idle rate only for app replicas at `minReplicas` > 0; jobs always active|
|Free grant|180,000 vCPU-s + 360,000 GiB-s + 2 M requests per subscription per month (≈ $7.56)|Whether it applies to Sandboxes: unverified|
|Sandboxes Hot / Cold Storage|$0.1428 / $0.024 per GiB-month|Meters effective 2026-12-01; docs still say storage billing "coming soon" at Premium Blob ZRS rates. Disk images, snapshots, volumes; the running OS disk is free|
|Dedicated vCPU / Memory|$0.080859 per vCPU-h / $0.006638 per GiB-h|Per running node (D4 = 4 / 16: $0.43/h; D8: $0.86/h)|
|Dedicated Plan Management, Environment Management, Planned Maintenance, Private Endpoint|$0.10/h each ($73/month)|Only when a Dedicated profile, private endpoint or planned maintenance is used; additive|
|Savings plan 1 y / 3 y|−15 % / −17 % on every meter above|Sandboxes use the same compute meters, so presumably covered: unverified|
|Side costs|ACR Basic $0.1666/day (≈ $5/month) + $0.10/GB; Service Bus Standard $10/month (13 M ops included) or Basic $0.05 per 1 M ops (no base, queues only); Log Analytics 5 GB/month free, then $2.99/GB|Internet egress (bandwidth) not priced here|

### Monthly cost (sandbox compute, pay-as-you-go)
|Load|Sandbox-hours/month (30 / 90 min)|Avg concurrency (90 min)|4 / 8 (30 / 90 min)|2 / 4 (30 / 90 min)|4 / 8 with 1-y savings plan|
|-|-|-|-|-|-|
|Low, 50/week|108 / 325|0.45|$66 / $197|$33 / $98|$56 / $167|
|Medium, 200/week|433 / 1,300|1.8|$262 / $786|$131 / $393|$223 / $668|
|High, 1000/week|2,167 / 6,500|8.9|$1,310 / $3,931|$655 / $1,966|$1,114 / $3,342|

- Fixed per deployment (≈ $25–110/month, typically ≈ $45): API 0.5 vCPU / 1 GiB at `minReplicas` 1 ($16 idle – $55 active, minus the free grant), dispatcher scaled to 0 (< $3 at high load when it only creates sandboxes), Service Bus Standard $10, ACR Basic $5, image storage 3 versions × 3.3 GB hot ≈ $1.50, Log Analytics $0–45 depending on volume. A private endpoint adds $73.
- Totals (4 / 8, 30–90 min, fixed included): low ≈ $90–310, medium ≈ $290–900, high ≈ $1,340–4,040 per month. The Anthropic API is not included and will dominate.
- The ≈ $45 fixed figure is the always-on control plane (API at `minReplicas` 1), not the idle minimum.

### Idle cost (everything scaled to 0)
|Item|Idle per month|
|-|-|
|Service Bus Basic / Standard|≈ $0 (no base, $0.05 per 1 M ops, queues only) / $10|
|ACR Basic|≈ $5.07|
|Log Analytics|First 5 GB free, then $2.99/GB|
|ACA app or job at 0 replicas; Consumption-only environment|$0; no environment fee|
|Sandboxes snapshot storage|Hot $0.1428 / cold $0.024 per GiB-month|
|Key Vault|≈ $0|
- Realistic idle minimum ≈ $5/month (Service Bus Basic) or ≈ $15 (Standard).

### Workload types
|Type|Size, duration|Needs|Runtime|
|-|-|-|-|
|AI agent run|4 vCPU / 8 GiB, 30–90 min|Docker, strong isolation|ACA Sandbox|
|Maintenance job (no AI, no full setup)|2 vCPU, ≈ 5 min|Neither|Plain event-driven ACA Job, KEDA 0..N: cheaper, lighter|

### Runner comparison (USD/month at 50 / 200 / 1000 runs/week, × 4.33)
|Option|AI 30 min|AI 90 min|Maintenance 5 min|
|-|-|-|-|
|ACA (4 vCPU / 8 GiB $0.0101/min; maint. 2 / 4 $0.0050/min)|65 / 262 / 1,309|196 / 786 / 3,928|5 / 22 / 109|
|GitHub larger runner 4-core $0.012/min; maint. 2-core $0.006/min|78 / 312 / 1,559|234 / 935 / 4,676|6.5 / 26 / 130|
|Azure DevOps Microsoft-hosted, $40 per parallel job, unlimited minutes|40 / 40 / 160+|40 / 80 / 400+|0 / 40 / 40|
|Managed DevOps Pools D4as_v5 $0.208/h + $15 per extra job; maint. D2as_v5|23 / 90 / 495|68 / 285 / 1,486|2 / 8 / 38|
- ADO hosted agents are 2-core only (disqualified for 4-vCPU AI runs), 360 min max (60 on the free tier); the flat price assumes steady load.
- Docker: yes on GitHub, ADO hosted and MDP VMs and in ACA Sandboxes; no in plain ACA Jobs.
- Isolation: fresh VM (GitHub, ADO hosted), microVM (Sandboxes), reusable VMs (MDP unless configured otherwise).
- Unverified: whether the ACA free grant (180k vCPU-s, 360k GiB-s; ≤ ≈ $7.56) covers jobs and sandboxes; GitHub 6 h job limit; ACA job timeout cap.
- Verdict: ACA Consumption wins for bursty work with idle periods (≈ $5 idle, scale to 0, microVM + Docker). At steady high load VMs are ≈ 3× cheaper per vCPU ($0.60 vs $0.208 per 4-vCPU hour): keep a VM-based pool (Managed DevOps Pools, or self-hosted on VMs or spot) as the option if Factory load becomes steady. Maintenance jobs cost within a few dollars everywhere.

### Break-even: Dedicated vs Consumption
- Per vCPU-hour with 4 GiB/vCPU: Dedicated $0.107, Consumption $0.180. A fully packed node is 40 % cheaper; one D4 for a month is $314 + $73 management vs $526 on Consumption: Dedicated wins above ≈ 74 % sustained utilisation of a single node (≈ 60 % with many nodes, fee amortised).
- For Factory runs Dedicated never breaks even: Sandboxes are billed only on Consumption meters (no Dedicated option documented); a 4-vCPU job does not fit a D4 (runtime reserves part of the node), so it needs a D8 ($0.86/h vs $0.60/h); bursty 30–90 min runs leave nodes idle; and Dedicated profiles cannot run Docker anyway (ADR-0034).
- Dedicated is only worth revisiting for the control plane when it grows past ≈ 3 vCPU of steady load.

### Scaling: what exists
- Sandboxes do not autoscale from a queue: they are created one by one through the data-plane API / SDK / CLI; no KEDA, no pools, no warm-instance setting. "Triggers" exist only for connector events (mail, SharePoint), not Service Bus or Storage queues.
- Native Sandboxes features: auto-suspend after idle, memory or disk snapshot on stop, resume or clone from a snapshot (sub-second), auto-delete N days after stop; a stopped sandbox has no compute charge.
- Quotas: 300 concurrent active cores and 3,000 API requests/minute per subscription and region (sandboxes.azure.com); Learn says "Sandboxes and Express are limited to 2,000 cores" (conflict, unverified). 300 cores = 75 concurrent 4-vCPU runs; reaching it fails create/start, so it is a hard stop, not a fairness mechanism.
- ACA apps: KEDA scale rules (`azure-servicebus`, `azure-queue`, managed identity), `minReplicas` 0 … `maxReplicas` ≤ 1,000, polling 30 s, cool-down 300 s.
- ACA event-driven jobs: KEDA ScaledJob semantics, one execution per message, `minExecutions` 0, `maxExecutions` (CLI: "per polling interval"; ARM: "per trigger", default 100; whether running executions count against it is unverified), `pollingInterval` 30 s, `parallelism`, `replicaTimeout`, `replicaRetryLimit` (≥ 1 recommended: platform maintenance can stop long replicas).
- Peak check: high load with 90-min runs needs 1,500 sandbox-hours/week; a global cap of 5 gives at most 840, so the cap must be ≥ 10 (≈ 20 for working-hour peaks).

### Scaling options
|Option|How|Docker|Cap|Fairness|Idle cost|Verdict|
|-|-|-|-|-|-|-|
|A. Event-driven ACA Job runs the agent|KEDA on Service Bus, 0..5 executions|No|`maxExecutions` (semantics unverified)|None per tenant|0|Rejected: no Docker, shared kernel (ADR-0034)|
|B1. Event-driven job per run, drives its sandbox until done|Job execution creates the sandbox, waits, deletes|In sandbox|`maxExecutions` = global cap|One queue: FIFO, none per tenant|0|Simple, but pays a 0.25-vCPU job for the whole run (+6 %: $246/month at high) and the cap semantics are unverified|
|B2. Dispatcher app scaled 0..2 on the queue, run state in a database|Receive → reserve slot (global + per-tenant count in DB, transactional) → create sandbox → complete message; sandbox reports done via an allowed callback host; a timer reconciles and deletes leaked or overdue sandboxes|In sandbox|DB-enforced global N and per-tenant M; quota as backstop|Per-tenant cap, round-robin over tenants with waiting runs|≈ 0 (scale to 0, 300 s cool-down)|**Chosen**|
|C. Native pools / warm sandboxes|Not offered; snapshots + resume are the closest|In sandbox|Quota only|None|Snapshot storage|Use snapshots for start time only|

## Decision
- Billing: Consumption only (Consumption-only workload-profiles environment; no Dedicated profile, no private endpoint unless a customer needs it). Sandboxes on Consumption meters; no savings plan until a month of real usage exists, then a 1-year plan sized to the steady baseline.
- Default run size 4 vCPU / 8 GiB; the 2 / 4 tier for runs without the Docker E2E tier halves the cost.
- Work intake: one Service Bus Standard queue `factory-runs`; message = run id (idempotency key), tenant id. Duplicate deliveries are no-ops because the run row moves `Queued → Starting → Running → Done/Failed` once.
- Dispatcher: ACA app, KEDA `azure-servicebus` rule, `minReplicas` 0, `maxReplicas` 2, managed identity. It does not hold a message or a job for the run's duration.
- Caps: global `MaxConcurrentRuns` (default 5, raise to ≥ 10 before high load) and per-tenant `MaxConcurrentRunsPerTenant` (default 2), counted in the database inside the slot reservation; a run over a cap stays `Queued` and is picked next by round-robin over tenants. The subscription quota (300 cores) is the last backstop.
- Every sandbox gets a hard deadline (run timeout + 10 min) and a reconciler deletes overdue ones; a failed run retries at most once, from a fresh sandbox.
- Start time: base disk image with pre-pulled test images; snapshots only if measured start time is a problem.
- Self-hosting: the same Bicep; caps, run size and region are parameters; the customer's subscription brings its own quota and free grant.

## Rejected
|Alternative|Why|
|-|-|
|Dedicated workload profiles|Sandboxes are not billed on them; a 4-vCPU run needs a D8; bursty load never reaches the ≈ 74 % utilisation break-even|
|ACA Job runs the agent (A)|No Docker, shared kernel|
|Event-driven job drives each sandbox (B1)|Pays a job for every run minute, no per-tenant cap, `maxExecutions` concurrency semantics unverified|
|Sandbox quota as the cap|Hard failure, subscription-wide, not per tenant|

## Consequences
- Costs: see In short; runs scale linearly.
- The Factory owns a small scheduler (slot reservation, round-robin, reconciler); test it with a fake sandbox client.
- The sandbox needs an egress Allow rule for the Factory's callback host.
- Raise the global cap and check the core quota before high load; a quota increase goes through a support request.
- Unverified: free grant and savings plan for Sandboxes meters; hot vs cold storage definition and when storage billing starts; 300 vs 2,000 core quota; `maxExecutions` semantics; allocatable resources per Dedicated node; Log Analytics volume; bandwidth cost.

Sources: https://prices.azure.com/api/retail/prices · https://learn.microsoft.com/azure/container-apps/billing · https://learn.microsoft.com/azure/container-apps/workload-profiles-overview · https://learn.microsoft.com/azure/container-apps/sandboxes-overview · https://learn.microsoft.com/azure/container-apps/quotas · https://sandboxes.azure.com/docs/sandboxes/limits · https://sandboxes.azure.com/docs/sandboxes/cost · https://sandboxes.azure.com/docs/sandboxes/triggers · https://learn.microsoft.com/azure/container-apps/jobs · https://learn.microsoft.com/azure/container-apps/scale-app · https://learn.microsoft.com/cli/azure/containerapp/job · https://techcommunity.microsoft.com/blog/appsonazureblog/azure-container-apps-sandboxes-now-generally-available/4559125 · https://azure.microsoft.com/pricing/details/container-apps/ · https://docs.github.com/en/billing/reference/actions-runner-pricing · https://learn.microsoft.com/azure/devops/pipelines/licensing/concurrent-jobs · https://learn.microsoft.com/azure/devops/managed-devops-pools/pricing
