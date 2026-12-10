# Integration test scenarios

|Scenario|Expect|
|-|-|
|Happy path|200/201/204, `Location` on create|
|Validation|400, `errors` per field|
|Business rule|422, `code`, `parameters`, translated `detail`|
|Not found / other tenant|404|
|Concurrency|Parallel writes: one OK, one 409 (412 with stale ETag)|
|Idempotency|Same key twice: same response, one effect|
|ETag|`If-None-Match` current → 304|
|Authorization|Missing permission → 403 (404 if existence sensitive)|
|Outbox|Event with tenant, trace, audit scope|
|Audit|Scope with field changes|
|Leakage|Unexpected exception → generic 500 + `traceId`|

Migrations run against the container at startup. Key flows also get a load test before release.
