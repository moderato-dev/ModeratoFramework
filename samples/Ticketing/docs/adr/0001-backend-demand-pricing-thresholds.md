# ADR-0001: Demand pricing thresholds

Accepted · backend · 2026-12-11

## Context
- Ticket prices follow demand: the price level of a performance comes from its occupancy (sold + held seats) and the time until it starts.

## Decision
- `DemandPricingPolicy` (Reservations.Domain) is a pure function with constants: Peak at ≥ 85 % (≥ 70 % within 48 h), High at ≥ 60 % (≥ 40 % within 48 h), Low under 20 % and more than 14 days out, else Normal.
- Factors: Low 0.90, Normal 1.00, High 1.15, Peak 1.30; unit price = base × factor, rounded half away from zero to whole cents.
- The level is fixed on the order line when seats are held; later demand changes never reprice an existing order.

## Rejected
|Alternative|Why|
|-|-|
|Configurable thresholds|No operator asked for it; constants are testable and reviewable in one place|
|Reprice at checkout|The buyer would see the price change under their hands|

## Consequences
- Changing a threshold is a code change with a test; old orders keep their price.
