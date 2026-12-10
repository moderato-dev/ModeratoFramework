# ADRs

Never delete; a replaced ADR gets `Superseded by ADR-x`. Create with the `write-adr` skill.
File: `<nr>-<category>-<title>.md`. Categories: backend, frontend, infra, security, testing, process, framework.

|#|Title|Cat|Status|
|-|-|-|-|
|[0001](0001-backend-modular-monolith-explicit-wiring.md)|Modular monolith, explicit wiring|backend|Accepted|
|[0002](0002-backend-result-pattern-with-union-errors.md)|Result pattern with union errors|backend|Accepted|
|[0003](0003-backend-repository-without-iqueryable.md)|Repository without IQueryable|backend|Accepted|
|[0004](0004-backend-audit-via-module-outbox.md)|Audit via module outbox|backend|Accepted|
|[0005](0005-backend-database-migrations.md)|Migrations: EF code-first or FluentMigrator|backend|Proposed|
|[0006](0006-framework-minimal-dependencies.md)|Minimal dependencies, nothing paid|framework|Accepted|
|[0007](0007-framework-monorepo-lockstep-versioning.md)|Monorepo, one version, Moderato.Sdk|framework|Accepted|
|[0008](0008-framework-deterministic-generators-first.md)|Generators before AI|framework|Accepted|
|[0009](0009-frontend-backend-localization-contract.md)|Localization contract, ICU|frontend|Accepted|
|[0010](0010-process-whitelist-auto-merge.md)|Whitelist auto-merge|process|Accepted|
|[0011](0011-framework-reviews-in-a-fork.md)|Reviews in a fork|framework|Experiment|
|[0012](0012-framework-package-structure.md)|Package structure|framework|Accepted|
|[0013](0013-framework-distribution-and-supply-chain.md)|Distribution and supply chain|framework|Accepted|
|[0014](0014-framework-documentation.md)|Documentation|framework|Accepted|
|[0015](0015-framework-changelog-and-upgrades.md)|Changelog and upgrades|framework|Accepted|
|[0016](0016-framework-docs-site-and-mcp.md)|Docs site and MCP|framework|Accepted|
|[0017](0017-framework-devcontainer-and-local-dependencies.md)|Devcontainer and local dependencies|framework|Proposed|
|[0018](0018-backend-result-api.md)|Result API|backend|Proposed|
|[0019](0019-backend-messaging-abstraction.md)|Messaging behind ports|backend|Proposed|
|[0020](0020-backend-jobs-abstraction.md)|Background jobs behind ports|backend|Proposed|
|[0021](0021-backend-reliability.md)|Reliability: transactions, idempotency, retry|backend|Proposed|
