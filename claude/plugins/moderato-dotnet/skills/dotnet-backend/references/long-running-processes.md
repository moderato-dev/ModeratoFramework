# Long-running processes (ADR-0041)

A flow over several steps, transactions or modules, waiting minutes to months. Never one transaction, never a saga library (MassTransit, NServiceBus, Rebus, Wolverine) or an own state-machine type. Contents: choose · rules · choreography · process manager · durable workflows · Logic Apps · tests.

## Choose (first match, per process)
|#|Situation|Use|
|-|-|-|
|1|One aggregate owns the lifecycle, other modules only react|Choreography (default)|
|2|Several aggregates or modules take part and none owns the whole; users ask for the status of the flow; undoing is decided in one place|Process manager|
|3|Many steps with branches, loops, fan-out/fan-in; running instances of older flow versions; slow external calls; services of several teams|Durable Task (new package: human approval)|
|4|Mostly SaaS or on-premises connectors, approvals in Outlook or Teams, the business edits the flow|Azure Logic Apps, at the edge|

A deadline in 1 or 2 → timeout: `On<TEvent>().ScheduleTimeout<TJob, TArgs>(…)` ([jobs.md](jobs.md)).
Move on when it hurts: choreography that needs more than about 8 handlers in 3 or more modules to understand → process manager; a process manager that reads as a script of steps with waits → Durable Task.

## Rules for every option
- A step = one aggregate, one `SaveChanges`; the next step starts from an integration event in the outbox.
- Handlers and jobs run more than once and out of order: the aggregate method checks its state and ignores a repeat. A participant without such a status (an account that books) relies on the inbox: its row commits with the save, so one message books once.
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
// Banking.Domain/Transfers/Transfer.cs — process manager: an ordinary aggregate; Id is the correlation ID.
public sealed class Transfer : AggregateRoot
{
    // … private constructor (EF Core binds it), properties with private setters

    public static Result<Transfer, TransferErrors.SameAccount> Start(
        AccountId from, AccountId to, Amount amount, TimeProvider time)
    {
        if (from == to)
            return new TransferErrors.SameAccount();

        var startedAt = time.GetUtcNow();
        var transfer = new Transfer(
            TransferId.New(time), from, to, amount, TransferStatus.Withdrawing, startedAt, version: 0);
        transfer.Raise(new TransferStarted(transfer.Id, startedAt.AddHours(TransferConstants.DeadlineInHours)));
        transfer.Request(TransferEntry.Withdrawal, from);
        return transfer;
    }

    public void RecordEntry(TransferEntry entry, bool isBooked)
    {
        switch (Status, entry, isBooked)
        {
            case (TransferStatus.Withdrawing, TransferEntry.Withdrawal, true):
                Status = TransferStatus.Depositing;
                Request(TransferEntry.Deposit, ToAccountId);
                break;
            case (TransferStatus.Withdrawing, TransferEntry.Withdrawal, false):
                Status = TransferStatus.Refused;
                break;
            case (TransferStatus.Depositing, TransferEntry.Deposit, true):
                Status = TransferStatus.Completed;
                break;
            case (TransferStatus.Depositing, TransferEntry.Deposit, false):
            case (TransferStatus.Expired, TransferEntry.Withdrawal, true): // late: give it back
                Status = TransferStatus.Refunding;
                Request(TransferEntry.Refund, FromAccountId);
                break;
            case (TransferStatus.Refunding, TransferEntry.Refund, _):
                Status = isBooked ? TransferStatus.Refunded : TransferStatus.RefundRefused;
                break;
            default: // a repeated answer changes nothing
                break;
        }
    }

    // Once the deposit is requested it may already be booked: the deadline no longer undoes anything.
    public bool Expire()
    {
        if (Status != TransferStatus.Withdrawing)
            return false;

        Status = TransferStatus.Expired;
        return true;
    }

    private void Request(TransferEntry entry, AccountId accountId) =>
        Raise(new TransferEntryRequested(Id, accountId, entry, Amount));
}
```
<!-- snippet: transfer-messaging -->
```csharp
// Banking.Module/BankingModule.cs
.Publishes<TransferStartedIntegrationEvent>()
.Publishes<TransferEntryRequestedIntegrationEvent>()
.Publishes<TransferEntryAnsweredIntegrationEvent>()
.Handles<TransferStarted, PublishTransferStarted>()
.Handles<TransferEntryRequested, PublishTransferEntryRequested>()
.Handles<TransferEntryAnswered, PublishTransferEntryAnswered>()
// the account books or refuses, and always answers
.On<TransferEntryRequestedIntegrationEvent>().HandleWith<BookTransferEntry>()
// the transfer takes its next step
.On<TransferEntryAnsweredIntegrationEvent>().HandleWith<RecordTransferEntry>()
// the deadline
.On<TransferStartedIntegrationEvent>().ScheduleTimeout<ExpireTransferJob, ExpireTransferArgs>(
    e => new(e.TransferId), e => e.DueAt, e => e.TransferId)
```
- It lives in the module that owns the process. Its domain events become `…Requested` integration events; participants answer with an event that carries the correlation ID, also when they refuse.
- Handler (`RecordTransferEntry`): load by correlation ID, one method call, save; the same shape as in [messaging.md](messaging.md#subscribe).
- Status endpoint: `GET /transfers/{transferId}` returns the aggregate's status; the starting `POST` answers 201 with its `Location`.
- The deadline ends the wait for the first answer; money withdrawn after it is refunded. Once the deposit is requested it may already be booked, so the deadline undoes nothing there.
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
