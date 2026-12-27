# Payments

The Payments module (`payments`): one payment per order, paid at a PSP (here the FakePsp, `tools/FakePsp`), confirmed by its signed webhook.

## Payment
|State|From|How|
|-|-|-|
|Pending|—|Reservations' `order-checkout-requested`, checked against `GetPayableOrderQuery` (amount, currency, `AwaitingPayment`); one per order|
|Succeeded|Pending, Cancelled|Webhook `session.paid` (a late success after a cancel still succeeds: the PSP has the money; Reservations rejects it → refund)|
|Failed|Pending|Webhook `session.declined`|
|Cancelled|Pending|Order expired/cancelled before payment; cancelled at the PSP first (already completed there → stays Pending for the webhook)|
|Refunded|Succeeded|Refund requested (back office, rejected payment, order cancelled after payment), then paid back by the PSP|

Every transition is idempotent; webhook events are applied once per provider event ID (`ProviderEvents` on the payment).
There is **no retry endpoint**: a failed payment cancels the order in Reservations (`CancelOrderAfterFailedPayment`), so the buyer starts a new order.

## Endpoints (`/api/payments`)
|Route|What|Who|
|-|-|-|
|`GET\|HEAD /orders/{orderId}/payment`|The order's payment with the PSP page (`redirectUrl`); ETag|the buyer of the order, or `payments.read`; others 404|
|`QUERY /`|Paged list, newest first; filters `state`, `orderId`, `customerId`, `startedFrom`, `startedBefore`|`payments.read`|
|`POST /{paymentId}/refund`|202 + `Location`; refund at the PSP follows; `Idempotency-Key`; audited `audit.payments.refund-requested`; only in the app (`[OnlyInApp]`): no tool for an AI|`payments.refund`|
|`POST /webhooks/fake-psp`|The PSP's notification; tenant = the signed merchant account; audited `audit.payments.notification-received`|anonymous, HMAC-signed|

Webhook: header `FakePsp-Signature: t=<unix>,v1=<hex HMAC-SHA256(secret, "<t>.<raw body>")>`, constant-time compare, 5 min tolerance.
Bad/stale/missing signature → 401 without detail; unknown merchant account or payment → 200 (logged, so the PSP stops retrying); concurrent write → 409 (the PSP retries).

## Messages
|Publishes|Body|
|-|-|
|`payments.payment-succeeded.v1`|order, payment, amount, currency, succeeded at|
|`payments.payment-failed.v1`|order, payment, reason, failed at|
|`payments.payment-refunded.v1`|order, payment, amount, currency, refunded at|
|`payments.payment-started.v1`, `payments.refund-requested.v1`|own follow-ups: open the PSP session, refund at the PSP (after the commit)|

|Subscribes|Does|
|-|-|
|`reservations.order-checkout-requested.v1`|start the payment (verified, deduplicated on the order)|
|`reservations.order-expired.v1`|cancel the pending payment at the PSP|
|`reservations.order-cancelled.v1`|paid → refund; otherwise cancel the pending payment|
|`reservations.order-payment-rejected.v1`|refund|

Partition key: the order ID. No AsyncAPI document (no generator in the framework yet): this table is the contract.

## PSP (port `IPaymentProvider`, adapter `Payments.Infrastructure.FakePsp`)
|Call|Idempotency key|
|-|-|
|`POST sessions` (merchant account = tenant, return URL = the order page)|payment ID|
|`POST sessions/{id}/cancel` (409 = completed, 404 = nothing to cancel)|—|
|`POST sessions/{id}/refunds`|`refund-<payment ID>`|

## Configuration
|Setting|Where|
|-|-|
|`Moderato:Http:Clients:fake-psp:BaseAddress`|`appsettings.json` (placeholder, https), Development `http://localhost:5280/`|
|`Payments:FakePsp:ReturnUrl`|the order page the PSP sends the buyer back to, with `{orderId}`; `appsettings.json` (placeholder), Development `https://localhost:7180/booking/orders/{orderId}`|
|`Payments:FakePsp:WebhookSecret`|secret, shared with `tools/FakePsp`: generated in Development into the user secrets (`AddModeratoSharedSecret`); Key Vault elsewhere|

## Wire it into the host (src/Ticketing.Host)
|File|Add|
|-|-|
|`Setup/TicketingModules.cs`|nothing: `builder.AddReferencedModules()` adds and audits the module (referenced by pattern)|
|`../Ticketing.Migrator/DatabaseMigrations.cs`|nothing: `AddReferencedModules()` migrates the module's migrations (found by `[assembly: ModuleMigrationsAssembly]` in `PaymentsMigrations.cs`)|

## Tests
- `src/Payments/Payments.Domain.Tests`: the aggregate.
- `src/Payments/Payments.IntegrationTests`: the module without the app: subscribers, webhook, endpoints; the PSP is `FakePspServer` (an `HttpMessageHandler`), orders are scripted (`ScriptedPayableOrders`).
- `tests/Ticketing.FlowTests`: the flows through all three modules, and the refund in the audit log.
