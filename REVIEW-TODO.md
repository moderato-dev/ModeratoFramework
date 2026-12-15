# Review todo

Temporary: items the owner wants to look at in the code before deciding. They move to GitHub Issues once the backlog is set up; then this file goes.

## Saga-like processes (ADR-0019 follow-up)
Read the Ticketing order flow, then choose how the framework supports long-running processes.

**How it works now:** the `Order` aggregate is the process; its `State` is the saga state and the guards in its methods are the transitions. Every step is one local transaction (aggregate + outbox rows, one `SaveChanges`), every step is idempotent, a timeout is a scheduled job, compensation is an event.

|Step|Code (`samples/Ticketing/src/`)|
|-|-|
|Hold seats: order `Pending`, raises `OrderPlaced`|`Reservations/Reservations.Domain/Orders/Order.cs:113`|
|Timeout scheduled from a subscriber (scheduler not transactional), dedup key `expire-hold:{orderId}`|`Reservations/Reservations.Application/Orders/ExpireHold/ScheduleHoldExpiry.cs`|
|Timeout fires: no-op when already paid/cancelled, else `Expired`|`Reservations/Reservations.Application/Orders/ExpireHold/ExpireHoldJob.cs`, `Order.cs:216` (`Expire`)|
|Checkout: `AwaitingPayment`, raises `OrderCheckoutRequested`|`Order.cs:177` (`RequestCheckout`)|
|Payments starts the PSP payment|`Payments/Payments.Application/Payments/StartPayment/StartPaymentForCheckout.cs`|
|Payment succeeded → `Paid` → seats sold|`Reservations/Reservations.Application/Orders/RecordPayment/RecordSucceededPayment.cs`, `Reservations/Reservations.Application/Seatings/SellSeats/SellOrderSeats.cs`|
|Payment failed → `Cancelled` (compensation: release seats, settle payment)|`Reservations/Reservations.Application/Orders/RecordPayment/CancelOrderAfterFailedPayment.cs`, `Order.cs:197` (`Cancel`), `Reservations/Reservations.Application/Seatings/ReleaseSeats/ReleaseOrderSeats.cs`, `Payments/Payments.Application/Payments/CancelPayment/SettlePaymentForCancelledOrder.cs`|
|Expired → compensation: release seats, cancel payment|`ReleaseOrderSeats.cs`, `Payments/Payments.Application/Payments/CancelPayment/CancelPaymentForExpiredOrder.cs`|
|Payment after expiry → `OrderPaymentRejected` → refund|`Payments/Payments.Application/Payments/RefundPayment/RefundRejectedPayment.cs`|
|Second timeout-style job|`Reservations/Reservations.Application/Orders/CancelOrder/CancelOrderJob.cs`|
|Wiring (subscriptions, jobs)|`Reservations/Reservations.Module/ReservationsModule.cs:102-140`, `Payments/Payments.Module/PaymentsModule.cs:59-75`|

**Pain points seen:** two classes per timeout (scheduling subscriber + job that loads, changes, saves); the flow is spread over two modules' registrations with no overview.

**Options to decide:**
- A. Document the pattern (skill reference "long-running processes", this order as the sample); no new code.
- B. A + timeout helper, e.g. `.On<OrderPlaced>().ScheduleTimeout<ExpireHoldJob>(e => e.ExpiresAt, e => new(e.OrderId))`: no scheduling subscriber, dedup key automatic.
- C. Declarative state-machine type (states, transitions, timeouts in one class).
- With any option: a flow overview generated from the messaging registry (publishes, subscribes, schedules), same work as the open AsyncAPI generator.

Proposal: A + generated overview now, B at the next timeout.
