# ADR-0041: Long-running processes: choreography, timeout helper, process-manager aggregate; durable workflows and Logic Apps as documented tools

Accepted · backend · 2026-12-17

Amended 2026-12-17 (#137): B is `.On<TEvent>().ScheduleTimeout<TJob, TArgs>(e => args, e => dueAt, e => correlation)` in `Moderato.Messaging`, which references only `Moderato.Jobs.Abstractions` (allowed by ADR-0042: another family's `.Abstractions`; no new package, no Messaging → Jobs runtime dependency). `TArgs` is explicit (C# infers no type argument once one is given; `TJob : IJob<TArgs>` checks it) and the correlation is explicit (args are not a key). The shared subscriber is no generated code; `MessageSubscription.TimeoutJob` shows the job in `IMessagingRegistry`. `CancelsTimeout` is not built (no app needs it; jobs stay idempotent); when one does, Jobs gets cancel-by-deduplication-key: both adapters already keep a key → job ID index. Ticketing had one timeout subscriber (`ScheduleHoldExpiry`), not three: `CancelOrderJob` is a fan-out, `RecalculatePriceLevelsJob` recurring.

Built 2026-12-23 (#62): the skill reference `long-running-processes.md` (`dotnet-backend`) with the decision guide and the durable-workflow and Logic Apps guidance; the process-manager snippet is Banking's `Transfer` (withdraw, deposit, refund on refusal, deadline). The scheduler emulator spike on .NET 11 waits for the first app that needs a durable workflow.

## In short
- **No single answer:** an app picks per process with the decision guide below; the framework supports several options at different depths: helpers it builds, pattern docs, or only docs for an existing tool.
- **Decided (2026-12-17):** (A) **choreography** as Ticketing's order flow does it (aggregate state machine + integration events + jobs as timeouts), documented as the default (the generated flow overview: #52, Later); (B) a **timeout helper** `.On<TEvent>().ScheduleTimeout<TJob>(…)` next to `.On<TEvent>().HandleWith<THandler>()` that replaces the subscriber class per timeout; (C) the **process-manager aggregate** pattern for flows that no single aggregate owns.
- **Documented, not wrapped:** (E) durable workflows: **Durable Task SDK + Durable Task Scheduler** by default on Azure, Durable Functions when the app already runs on Functions; (F) **Azure Logic Apps** for connector-heavy and approval flows at the edge. Stateless may be used inside an aggregate with many states.
- **How to choose:** the [decision guide](#decision-guide-for-app-builders) below (five questions).
- **Not supported:** library sagas that bring their own bus (MassTransit, NServiceBus, Rebus, Wolverine) and an own declarative state-machine type: they replace or duplicate Moderato.Messaging and the aggregate.

## Context
- Owner, 2026-12-16 (#62): "I think we should support our applications in this. But it all depends on the case. So: ADR with different options and we can work out multiple so the app can choose what fits best. We provide tools, patterns, helpers or just documentation for existing tools. This documentation has some guidance on which to choose."
- Ticketing's order flow (`samples/Ticketing/src`) is a process across Reservations and Payments without a coordinator: the `Order` aggregate is the state machine (`Place` → `RequestCheckout` → `RecordPayment` / `Cancel` / `Expire`, each guarded and idempotent); Payments reacts to `OrderCheckoutRequested`, `OrderExpired`, `OrderCancelled`, `OrderPaymentRejected` (compensation: cancel at the PSP, refund); Reservations reacts to `PaymentSucceeded` / `PaymentFailed` and to its own events (sell or release seats). Wiring: `ReservationsModule.cs` (10 subscriptions, 3 jobs), `PaymentsModule.cs` (6 subscriptions).
- A timeout costs two classes: a subscriber (`ScheduleHoldExpiry`: `OrderPlaced` → `ScheduleAsync(ExpireHoldArgs, ExpiresAt, Deduplicate("expire-hold:<id>"))`) and the job (`ExpireHoldJob`: load, `order.Expire(time)`, save). The subscriber is needed because the scheduler is not transactional (ADR-0020).
- Forces: one `SaveChanges` per use case, no transaction across modules (ADR-0021); integration events through the outbox, explicit registration, no scanning (ADR-0019); jobs idempotent, at-least-once (ADR-0020); modules may become services (ADR-0001); minimal dependencies, nothing paid, new package = human approval (ADR-0006).
- Choreography gets hard to follow as steps grow: the flow is spread over handlers in several modules; nobody can answer "where is process X now" without reading every aggregate.

### Facts checked 2026-12-16 (web; unverified items marked ?)
|Tool|Version (date)|Licence / pricing|.NET, hosting|
|-|-|-|-|
|MassTransit|9.3.1 (16 Dec 2026); 8.5.13 (13 Dec 2026)|v9 commercial (Massient); v8 permissive, security patches through at least end 2026; price ? (early target $400/month SMB, not confirmed)|Saga state machines are a core feature; licence scope per feature ?|
|NServiceBus|10.2.11 (9 Dec 2026)|Commercial (Particular), free for development, production per logical endpoint, small-business discounts; no runtime enforcement; exact prices ?|net10.0|
|Rebus|8.11.0 (26 Nov 2026)|MIT; Rebus Pro commercial add-on|net8.0, netstandard2.0|
|Wolverine (WolverineFx)|7.1.1 (14 Dec 2026)|MIT; 13–15 package dependencies; CritterWatch tooling commercial|net10.0, net11.0|
|Stateless|5.21.0 (22 Nov 2026)|Apache-2.0, no dependencies|up to net11.0|
|Durable Task SDK (`Microsoft.DurableTask.*`)|1.28.0 (4 Nov 2026)|MIT; standalone (without Functions) its backend is the Durable Task Scheduler, a paid Azure service|netstandard2.0 (loads on .NET 11; tested support ?); runs on Container Apps, App Service, AKS|
|Durable Task Scheduler|Dedicated GA Nov 2025; Consumption GA Mar 2026|Dedicated: fixed monthly price per capacity unit, 2,000 actions/s per CU, ≤ 3 CUs, 90-day retention, HA needs 3 CUs. Consumption: per action dispatched, 500 actions/s, 30-day retention. Regional prices ?. Local emulator: container `mcr.microsoft.com/dts/dts-emulator`|Backend for Durable Functions and the Durable Task SDK|
|Durable Functions|isolated worker|Functions plan + backend (Azure Storage, MSSQL, Durable Task Scheduler)|in-process model end of support 10 Nov 2026; .NET 11 on Functions ?|
|Dapr Workflow (`Dapr.Workflow`)|1.19.1 (10 Nov 2026)|MIT (CNCF)|SDK docs list net8–10; Container Apps' managed Dapr does not support the workflow SDK (docs) → AKS or own sidecar|
|Temporal (`Temporalio`)|1.23.0 (8 Dec 2026)|SDK + server MIT; Temporal Cloud from $50 per million actions + storage, no minimum|netstandard2.0; not an Azure service|
|Azure Logic Apps|-|Consumption: per action execution (free built-in quota); Standard: reserved vCPU/memory (example region WS1 ≈ $175/month) + connector calls|Stateful run up to 90 days by default (Consumption: retention 7–365 days)|

## Options
|#|Option|What it is|Fits Moderato's building blocks|
|-|-|-|-|
|A|Choreography (Ticketing today)|Each aggregate owns its part of the state; modules react to integration events; a timeout is a delayed job that calls an idempotent aggregate method|Exactly: outbox, `IIntegrationEventHandler`, `IJobScheduler` + dedup key, aggregates with guards. No new code|
|B|A + timeout helper|`.SubscribesTimeout<OrderPlacedIntegrationEvent, ExpireHoldJob, ExpireHoldArgs>(ReservationsMessageTypes.OrderPlaced, e => new(e.OrderId), e => e.ExpiresAt)` (since #17/#22 the shape becomes `.On<OrderPlacedIntegrationEvent>().ScheduleTimeout<ExpireHoldJob>(e => new(e.OrderId), e => e.ExpiresAt)`: wire name, job name and args type come from the types) in the module's messaging registration, next to `.Subscribes<TEvent, THandler>(wireName)` with the same explicit wire name (ADR-0019) and counting as the module's one subscription to it; the generated subscriber calls `ScheduleAsync` with dedup key `<job name>:<correlation>` (for Ticketing `reservations.expire-hold:<id>` instead of today's `expire-hold:<id>`; jobs are idempotent, so a duplicate scheduled during the switch is harmless); optional `.CancelsTimeout<TEvent, TJob>(wireName, e => correlation)` on a later event (an optimisation: the job stays idempotent). `IJobScheduler.CancelAsync(jobId)` takes the job ID, not the key: either the helper stores the job ID per key, or Jobs gets cancel-by-dedup-key (decided in the helper's issue)|Same ports; one generated subscriber instead of a class per timeout; visible in `IMessagingRegistry`, so the flow overview shows it|
|C|Process-manager aggregate|An aggregate per process instance (ID = correlation ID, e.g. `CheckoutProcessId`), persisted with its repository and optimistic concurrency; integration-event handlers load it by correlation ID and call a method; it changes state and raises domain events whose handlers publish `…Requested` integration events through the outbox (as `OrderCheckoutRequested`), because Moderato.Messaging carries integration events only; timeouts via B; status queryable|Uses only existing parts: aggregate, repository, outbox, jobs, one `SaveChanges`. Lives in the module that owns the process (or a small process module)|
|D1|Own declarative state machine|A Moderato type describing states, events, transitions (issue option C)|Second style next to aggregates; duplicates what an aggregate with guards already is|
|D2|Stateless inside an aggregate|Library state machine as the aggregate's private transition table; no persistence, no messaging|Fits: the aggregate stays the boundary; one dependency-free package (approval needed)|
|D3|MassTransit / NServiceBus / Rebus / Wolverine sagas|Saga state machines on the library's own bus, outbox, persistence and timeout scheduling|Replace Moderato.Messaging (ADR-0019) rather than plug into it; MassTransit v9 and NServiceBus paid|
|E1|Durable Task SDK + Durable Task Scheduler|Orchestration as code (deterministic, replayed from history), activities, durable timers, external events, sub-orchestrations, fan-out/fan-in|A worker host runs orchestrations; an activity calls one module use case (application layer); start from an integration-event subscriber (so the start is outbox-safe), raise external events from subscribers; context (tenant, user) passed explicitly as input|
|E2|Azure Durable Functions|Same model on Azure Functions|As E1, when the app already hosts on Functions (`architecture.md` hosting)|
|E3|Dapr Workflow|Same model through the Dapr sidecar|Only if the app already runs Dapr; not on Container Apps' managed Dapr|
|E4|Temporal|Same model, own server or Temporal Cloud|Only if the organisation already runs Temporal; outside Azure|
|F|Azure Logic Apps|Designer/JSON workflows with 1,000+ connectors, approvals (Outlook, Teams), B2B|Outside the modules: calls module endpoints with `Idempotency-Key` (ADR-0021) or reacts to integration events on Service Bus; holds no domain rules|

### When it fits
|#|Duration|Steps|Compensation|Human steps|Cross-module / cross-service|Volume|Cost to the app|
|-|-|-|-|-|-|-|-|
|A|Seconds to months (jobs persist in Hangfire)|2–6 per owner aggregate|Each module undoes its own part on an event (refund on `OrderPaymentRejected`)|A use case per step (endpoint), timeout as job|Yes, through events; survives the module → service split|High (outbox + jobs scale with the host)|None|
|B|As A|As A|As A|As A|As A|As A|One line per timeout|
|C|Minutes to months|4–15, several participants, no natural owner|Central: the process decides what to undo|Yes: waits in a state, timeout via B|Yes|High; one row per instance|One aggregate + table + handlers|
|D2|-|Many states/triggers in one aggregate|-|-|-|-|One package|
|D3|Any|Any|Saga-driven|Yes|Yes|High|Licence (MassTransit v9, NServiceBus) and a second messaging stack|
|E1/E2|Minutes to months (retention 30/90 days of history after completion)|Many, branching, loops, fan-out/fan-in|In code (try/catch → compensating activities)|External events + durable timers|Yes, also across services and teams|Very high (2,000 actions/s per CU)|Scheduler (per action or per CU) + worker compute; determinism and versioning of running instances to learn|
|E3/E4|As E1|As E1|As E1|As E1|As E1|Very high|Sidecar or server to run (Dapr) / Temporal Cloud or self-hosted cluster|
|F|Up to 90 days per run by default|Linear, connector calls|Scope + run-after branches|Approval connectors built in|Integrations with SaaS and on-premises|Moderate|Per action or WS plan; logic outside code review and tests|

## Decision guide (for app builders)
1. One aggregate owns the lifecycle and other modules only react? → **A**. Each deadline → **B**.
2. Several modules take part, no aggregate owns the whole, the process has its own status users ask about, or undo decisions need one place? → **C** (timeouts via B). Many states in that aggregate → **D2** (Stateless) after approval.
3. Many steps with branching, loops or fan-out/fan-in, versioned flow code, calls to slow external systems with retries, or the process spans services of different teams? → **E1** (E2 if the host is Azure Functions; E3/E4 only when the platform is already chosen).
4. Mostly SaaS or on-premises connectors, approvals in Outlook/Teams, business wants to edit the flow? → **F**, at the edge of the app; domain rules stay in modules.
5. Smell check: understanding A needs more than ~8 handlers in 3+ modules → move to C; C's handlers become a script of steps with waits → move to E1.

## What the framework provides
|#|Provided as|Content|
|-|-|-|
|A|Pattern doc + tool (ours)|Skill reference "long-running processes" (rules: aggregate method per step, idempotent, guards; timeout = job; compensation = event + handler in the owning module), Banking snippet; **flow overview** (#52, Later) generated from `IMessagingRegistry` + job registrations (Mermaid in the module docs, as the issue proposed)|
|B|Helper (ours)|`.On<TEvent>().ScheduleTimeout<TJob>(…)` on the module messaging builder (optional later: `.On<TEvent>().CancelTimeout<TJob>(…)`; not in the first build), tests, `PublicAPI`, `Moderato.Messaging.md` / `Moderato.Jobs.md`; Ticketing's `ScheduleHoldExpiry` becomes one line|
|C|Pattern doc (ours)|Reference + Banking snippet: correlation ID as typed ID, lookup by correlation, one method per incoming event, status endpoint, timeout via B; no base class (an aggregate is an aggregate)|
|D2|Documentation of an existing tool|When Stateless helps inside an aggregate; transitions return domain errors (ADR-0002), never exceptions|
|E1/E2|Documentation of an existing tool|Guide: worker host next to modules, activity = use-case call, start and external events from subscribers, explicit context, idempotent activities, emulator for tests; no Moderato package until an app needs one (then an issue for an adapter)|
|E3/E4, F|Documentation of an existing tool|Short "when and how to connect" sections (F: `Idempotency-Key`, integration events on Service Bus)|
|D1, D3|Nothing|Rejected below|

## Decision
Owner, 2026-12-17: accepted, trimmed. What we provide lets apps build with less code and leaves room to choose; nothing up front that no app needs yet.
- **A choreography** is the default; Ticketing's order flow is the reference.
- **B timeout helper** is built now: `.On<TEvent>().ScheduleTimeout<TJob>(...)`; Ticketing uses it and its 3 timeout subscriber classes go (#62).
- **C process manager** is a documented pattern only (an aggregate keyed by the correlation ID), with a Banking snippet; no base class until a real app needs one.
- **E1/E2 Durable Task SDK / Durable Functions** and **F Logic Apps**: decision-guide docs only, no wrapper.
- No own state-machine type; no MassTransit, NServiceBus, Rebus or Wolverine. Stateless (**D2**) inside an aggregate only after package approval (ADR-0006).
- The generated flow overview stays with #52 (Later).
- Every option keeps the reliability rules: a step = one `SaveChanges`, side effects after the commit, idempotent receivers (ADR-0021).

## Rejected
|Alternative|Why|
|-|-|
|D1 Own declarative state-machine type|More framework code and a second style; the aggregate with guards already is the state machine, Stateless covers the rest|
|D3 MassTransit sagas|v9 commercial; needs MassTransit as the bus, replacing Moderato.Messaging (ADR-0019)|
|D3 NServiceBus sagas|Commercial; the whole Particular stack instead of ours|
|D3 Rebus / Wolverine sagas|MIT, but own bus, outbox and (Wolverine) code generation and discovery; conflicts with explicit wiring (ADR-0019)|
|Elsa Workflows|Workflow server + designer with its own runtime and persistence; not checked in depth (version, size ?); E1 covers code-first durable flows|
|E as the default for every process|Extra infrastructure and cost, determinism and versioning rules, context not propagated; most processes fit A–C|
|F for domain processes|Rules outside the code, reviews and tests; fine at the integration edge only|

## Consequences
- Skill reference in `moderato-dotnet` (`long-running-processes.md`) and a Banking snippet for C (`Transfer`).
- Follow-up issues: timeout helper (B) with its package placement (the messaging builder lives in Messaging, scheduling in Jobs); flow overview generator (#52, Later); process-manager snippet; durable-workflow guide (Durable Task SDK + scheduler emulator spike on .NET 11).
- Apps choose per process; the Ticketing sample stays on A + B (its order flow has a natural owner).
- Facts marked ? are re-checked when the related issue starts.
