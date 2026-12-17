# ADR-0003: Buyers list only their own orders

Accepted · security · 2026-12-11

## Context
- `FindOrders` serves the back office (all orders of the tenant) and customers.

## Decision
- A customer's search is always filtered on their own user id, whatever the request body says; back-office readers see the tenant's orders.
- `CancelOrder` follows the same rule: the owner or the back office.

## Rejected
|Alternative|Why|
|-|-|
|Trust the customer filter in the request|Any buyer could read other buyers' orders|

## Consequences
- The filter is enforced in the endpoint; the flow tests cover a customer asking for someone else's orders.
