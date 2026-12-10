# Shell (`@moderato/shell`)

- Providers: query client, router, i18n, auth, telemetry.
- Auth: usually BFF (cookie, no tokens in JS); partial authorization.
- Global error boundary; unsaved-changes guard; auto logout.
- Runtime config loaded at startup (backend URLs; feature flags later: from a backend endpoint per user/tenant, via a hook).
- OpenTelemetry: one trace browser → backend; Core Web Vitals to Application Insights.
- Later pluggable features: roles, users, notification center.
