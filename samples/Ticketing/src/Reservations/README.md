# Reservations

The Reservations module (`reservations`): seatings (one per performance on sale), orders (hold → checkout → paid) and discount codes. Generated with `dotnet new moderato-module`; reaches other modules only through their contracts.

## Endpoints (`/api/reservations`)
|Route|Use case|Permission|
|-|-|-|
|`GET\|HEAD /performances/{performanceId}/seat-map`|Seat states and current prices; ETag|place, manage or read|
|`POST /orders` (`Idempotency-Key`)|Hold ≤ 8 seats (setting `MaxSeatsPerOrder`) for 15 min, all or nothing; 201; 409 when taken|`reservations.orders.place`|
|`GET\|HEAD /orders/{orderId}`|Order; ETag; others' orders 404|place (own), manage, read|
|`POST\|DELETE /orders/{orderId}/discount-code`|Apply / remove a code|place (own), manage|
|`POST /orders/{orderId}/checkout`|→ AwaitingPayment; event to Payments|place (own), manage|
|`POST /orders/{orderId}/cancel`|Cancel; seats released|place (own), manage|
|`QUERY /orders`|Back office and readers: the tenant's orders; customers: their own only|place, manage, read|
|`POST /discount-codes` (`Idempotency-Key`), `POST /discount-codes/{id}/deactivate`, `QUERY /discount-codes`|Discount codes|`reservations.discounts.manage` (list: also read)|
|`GET\|HEAD /discount-codes/{discountCodeId}`|One code: usage, remaining, validity, status now (`DiscountCodeStatus`), the paid orders that redeemed it; no ETag (the status follows the clock; `WithETag` takes only the version); the create's `Location`|`reservations.discounts.manage`|
|`GET\|HEAD /settings/orders`, `PUT /settings/orders`|The order settings of this tenant (`OrderSettings`); no value = follow the platform. Locked by the platform: 409|`reservations.settings.manage-tenant`|
|`PUT /platform/settings/orders`|The default of every tenant, the most a tenant may set, or a lock; no tenant. Tenants above a lower limit: `correction` says what happens to them|`reservations.settings.manage-platform`|
|`GET\|HEAD /platform/settings/orders/tenants-to-correct`|How many tenants are above a new limit, before saving it|`reservations.settings.manage-platform`|

Endpoints that accept several permissions use `RequireAnyPermission`.

## Rules worth knowing
- Price = Catalog base price × demand factor of the seating's level (Low 0.90, Normal 1.00, High 1.15, Peak 1.30), rounded half away from zero to a cent; an order fixes its prices at the hold. Thresholds: `Reservations.Domain/Seatings/DemandPricingPolicy.cs`, specified in `src/Reservations/Reservations.Domain.Tests/Seatings/PricingByDemand.cs`.
- Discount: the best single one of the order's code and the group discount (≥ 4 tickets, 10 %); a tie goes to the group; the total never drops below 50 % of the subtotal.
- A free order (total 0) is paid at checkout: `OrderPaid` without a payment, Payments is not asked.
- Holding saves the seating (contended: version conflict → 409) and the new order in one `SaveChanges` (`IOrderRepository.Add`, then `ISeatingRepository.SaveAsync`).
- A code is unique per tenant: an existing one → `DiscountCodeErrors.NotAvailable` (`discount-codes.not-available`, 409). Two creates of the same code at once: the unique index refuses the second with the same error (`DiscountCodeRepository`, `SaveErrors`).
- Effects on other aggregates go through the module's own events: order placed → `expire-hold` job; order cancelled/expired → seats released; order paid → seats sold; discount code used → redemption counted.

## Messages
|Direction|Type|Handler / publisher|
|-|-|-|
|In (Catalog)|`catalog.performance-put-on-sale.v1`|`OpenSeatingForPerformance` (idempotent: the seating's ID is the performance's)|
|In (Catalog)|`catalog.performance-cancelled.v1`|`CloseSalesForCancelledPerformance` (one `reservations.cancel-order` job per open order)|
|In (Catalog)|`catalog.performance-completed.v1`|`CloseSalesForCompletedPerformance`|
|In (Identity)|`identity.app-user-roles-changed.v1`|`CancelOrdersOfCustomerWithoutRoles`: no role left → one `reservations.cancel-order` job per unpaid order (`AccessLost`); paid orders stay|
|Out|`reservations.order-checkout-requested.v1`, `order-cancelled.v1`, `order-expired.v1`, `order-paid.v1`, `order-payment-rejected.v1`|`ReservationsMessageTypes`, records in `Reservations.Application.Contracts/Orders`|
|Out + in (own)|`reservations.order-placed.v1`, `reservations.discount-code-used.v1`|Internal follow-ups (above)|

Jobs: `reservations.expire-hold` (delayed), `reservations.cancel-order` (enqueued), `reservations.recalculate-price-levels` (every 5 min, per tenant, Europe/Brussels).

## Payments
- Read by Payments: `IPayableOrders.GetAsync(orderId, ct)` → `PayableOrder(OrderId, AmountInCents, Currency, State, ExpiresAt, CustomerId)` (`Reservations.Application.Contracts/Orders`; `CustomerId` = who may see the payment).
- Subscribed in `ReservationsModule.Install` (thin `IIntegrationEventHandler`s in `Orders/RecordPayment`: `RecordSucceededPayment`, `RecordFailedPayment`; tested in `src/Reservations/Reservations.IntegrationTests/Payments` and `tests/Ticketing.FlowTests`):

|Event|Calls|Effect|
|-|-|-|
|`payments.payment-succeeded.v1` (order id, payment id, amount)|`Reservations.Application.Orders.RecordPayment.MarkOrderPaid.HandleAsync(new SucceededPayment(orderId, paymentId, amountInCents), ct)`|Paid → seats sold, code redeemed; expired/cancelled/already paid/wrong amount → `reservations.order-payment-rejected.v1` (refund)|
|`payments.payment-failed.v1` (order id, payment id, reason)|`Reservations.Application.Orders.RecordPayment.CancelOrderAfterFailedPayment.HandleAsync(new FailedPayment(orderId, paymentId, reason), ct)`|Awaiting payment → cancelled (`PaymentFailed`), seats released|

## Add a use case
`dotnet new moderato-feature -n <UseCase> --module Reservations --aggregate <Aggregate> --kind command|query|get|lookup`
