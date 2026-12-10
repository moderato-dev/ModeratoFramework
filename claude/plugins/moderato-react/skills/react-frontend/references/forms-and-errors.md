# Forms and errors

## Forms (TanStack Form)
- Client validation hand-written for UX; reuse simple OpenAPI constraints (pattern, min/max length).
- Async validation via backend helpers (uniqueness). Backend stays authoritative.
- Save disabled when the form equals its original values.
- 400 `errors` from Problem Details shown on the matching field.

## Errors
- Error boundary per route + global one in the shell.
- 4xx business errors: at the field or as a message (translated `detail`, or `code` + `parameters` for richer UI).
- 5xx: generic message + `traceId`.
- 4xx from our own frontend are logged (may reveal missing frontend checks).
