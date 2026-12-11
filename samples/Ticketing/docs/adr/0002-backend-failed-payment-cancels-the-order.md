# ADR-0002: A failed payment cancels the order

Proposed · backend · 2026-12-11

## Context
- Payments reports `payments.payment-failed.v1` when the PSP declines. Seats stay held until the order lapses.

## Decision
- Reservations cancels the order awaiting payment (`CancellationReason.PaymentFailed`) and releases its seats. No retry of the payment.
- The handler is idempotent: an order in any other state is left alone.
- The buyer starts a new order; the seats are free again for anyone.

## Rejected
|Alternative|Why|
|-|-|
|Keep the order for a retry|Holds seats for a buyer who may have left; retry logic and a second payment per order|

## Consequences
- Simple order lifecycle; a declined buyer may lose seats to someone else.
