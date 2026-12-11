---
name: observability
description: Applies Moderato observability conventions - OpenTelemetry in backend and frontend, trace propagation through HTTP, events and jobs, log buffering, Application Insights. Use when adding logging or instrumentation, or propagating context through messages.
---

# Observability

- OpenTelemetry everywhere: one trace browser → backend → modules → handlers → workers. Goal: root cause analysis by people and AI.
- W3C `traceparent`: automatic over HTTP. Outbox/events/queues: infrastructure writes it into the message, the worker restores it.
- External trace headers not trusted blindly; no baggage to third parties.

## Logging
- Log generously (incl. Trace/Debug) with **log buffering** (`Microsoft.Extensions.Diagnostics`, wired by `AddModeratoServiceDefaults`): flushed only when a request fails (status >= 400); an unhandled exception always flushes.
- Record 4xx too (own frontend may miss a check).
- Buffering is per request on .NET 11.1 (`Moderato.ServiceDefaults`, `LogBuffering` options); `Logging:LogLevel` must allow Debug/Trace for the app's own categories or nothing reaches the buffer.
- Message templates only; no personal data or secrets.

## Sinks
- Application Insights default; Serilog rolling file possible with the same buffering. Locally the standalone Aspire Dashboard image as OTLP viewer (compose profile `telemetry`; no Aspire packages, ADR-0017).
