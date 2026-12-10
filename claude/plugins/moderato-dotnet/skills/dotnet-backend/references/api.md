# API

## Endpoints
- Minimal APIs; endpoint calls the handler. One class per use case in `<M>.Api/<Area>/<UseCase>/`.
- Declare name, summary, authorization, responses, problems. Map every error explicitly.

## OpenAPI
- Complete spec, Scalar UI, example on every property, data annotations for constraints.
- Frontend client generated from the spec; CI fails when they differ.

## Validation
- Backend validates everything. Shape → data annotations (400). Rules → domain (422).
- Helper endpoints (e.g. uniqueness check) for async form validation.

## QUERY
Complex searches use HTTP `QUERY`, not `POST /search`: `app.MapMethods(path, ["QUERY"], ...)`.

## Paging
- Always; default 25, max 100 (more → 400); out-of-range page → 200 empty list + correct metadata.
- Response: items, page, pageSize, totalItems, totalPages (`hasNext`/`hasPrevious` optional).
- Stable default sort per type, unique key as tiebreaker.
- Offset paging; cursor only with a reason (sync, infinite scroll).

## Concurrency
- Aggregate version → `ETag`. `HEAD` = headers only. `GET` + matching `If-None-Match` → 304.
|Update style|Rule|
|-|-|
|PUT + `If-Match` (default)|Mismatch 412, missing 428|
|PATCH (JSON Patch)|`test` per changed field on its original value, then `replace`; conflicting field → 409 listing fields; rules re-validated (422); no `If-Match`; list items by ID or whole list as one field|

## Idempotency and limits
- Create endpoints: `.RequireIdempotencyKey()` (`Idempotency-Key` header).
- Strict request timeout, max body size, graceful shutdown; relax per endpoint (uploads).

Versioning: per project, not standardised. Code: [example-application-api.md](example-application-api.md).
