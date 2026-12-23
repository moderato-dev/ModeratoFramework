# Long-running processes (ADR-0041)

A flow over several steps, transactions or modules, waiting minutes to months. Never one transaction, never a saga library (MassTransit, NServiceBus, Rebus, Wolverine) or an own state-machine type. Contents: choose · rules · choreography · process manager · durable workflows · Logic Apps · tests.

## Choose (first match, per process)
|#|Situation|Use|
|-|-|-|
|1|One aggregate owns the lifecycle, other modules only react|Choreography (default)|
|2|A deadline in any of these|Timeout: `On<TEvent>().ScheduleTimeout<TJob, TArgs>(…)` ([jobs.md](jobs.md))|
|3|Several aggregates or modules take part and none owns the whole; users ask for the status of the flow; undoing is decided in one place|Process manager|
|4|Many steps with branches, loops, fan-out/fan-in; running instances of older flow versions; slow external calls; services of several teams|Durable Task (new package: human approval)|
|5|Mostly SaaS or on-premises connectors, approvals in Outlook or Teams, the business edits the flow|Azure Logic Apps, at the edge|

Move on when it hurts: choreography that needs more than about 8 handlers in 3 or more modules to understand → process manager; a process manager that reads as a script of steps with waits → Durable Task.

## Rules for every option
- A step = one aggregate, one `SaveChanges`; the next step starts from an integration event in the outbox.
- Handlers and jobs run more than once and out of order: the aggregate method checks its state and ignores a repeat or a late answer.
- A refusal the flow must react to is an answer (event), not a rejected message: `Reject` goes to the dead letters and the process waits forever.
- Undo = a new step (refund, release), never a rollback. The step that cannot be undone goes last.
- Every wait on something outside the app has a deadline.

## Choreography
- The owning aggregate is the state machine: a method per step, guarded by its status. Modules react to each other's events; nobody coordinates.
- Each module undoes its own part when the event says so (order cancelled → seats released, payment refunded).
- Deadline: a timeout on the event that starts the wait; the job calls an idempotent method (`order.Expire(time)`).
- Reference: Ticketing's order flow (`samples/Ticketing/src/Reservations`, `Payments`).

## Process manager
An aggregate per process instance; its typed ID is the correlation ID every message carries. No base class. Example: a transfer takes money from one account, puts it on another and gives it back when that fails.
<!-- snippet: transfer -->
```csharp
```
<!-- snippet: transfer-messaging -->
```csharp
```
- It lives in the module that owns the process. Its domain events become `…Requested` integration events; participants answer with an event that carries the correlation ID, also when they refuse.
- Handler (`RecordTransferEntry`): load by correlation ID, one method call, save; the same shape as in [messaging.md](messaging.md#subscribe).
- Status endpoint: `GET /transfers/{transferId}` returns the aggregate's status; the starting `POST` answers 201 with its `Location`.
- A deadline only undoes what has not happened yet; a late answer after it is compensated.
- An undo that is refused too gets its own status (`RefundRefused`): a person decides.
- Many states and triggers in one aggregate: the package `Stateless` as its private transition table, after human approval; a forbidden transition returns a domain error, never an exception.

## Durable workflows (no Moderato package)
Durable Task SDK (`Microsoft.DurableTask.*`) with the Durable Task Scheduler (paid Azure service); Durable Functions when the app already runs on Functions; Dapr Workflow or Temporal only when that platform is already in use.
- The orchestration runs in a worker host next to the modules. It is replayed: no clock, random value, I/O or DI service in it, only activities and durable timers.
- Activity = one use case of a module, idempotent (it is retried).
- Start it and raise its external events from an integration-event subscriber, so the start goes through the outbox; instance ID = correlation ID.
- Tenant, user and culture do not flow along: pass them as input and set them in the activity.
- Test against the scheduler's emulator container.

## Logic Apps
- At the edge only; domain rules stay in the modules.
- It calls module endpoints with an `Idempotency-Key`, or reacts to integration events on Service Bus.

## Tests
- Domain: every transition, every answer twice, the answer after the deadline (`Banking.Domain.Tests/Transfers`).
- Flow: start over HTTP, relay until nothing is left, assert the status and both sides (`Banking.IntegrationTests/Flows/TransferringMoney`).
