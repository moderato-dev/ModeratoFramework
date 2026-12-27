# ADRs

Never delete; a replaced ADR gets `Superseded by ADR-x`. Create with the `write-adr` skill.
File: `<nr>-<category>-<title>.md`. Categories: backend, frontend, infra, security, testing, process, framework.

|#|Title|Cat|Status|
|-|-|-|-|
|[0001](0001-backend-modular-monolith-explicit-wiring.md)|Modular monolith, explicit wiring|backend|Accepted|
|[0002](0002-backend-result-pattern-with-union-errors.md)|Result pattern with union errors|backend|Accepted|
|[0003](0003-backend-repository-without-iqueryable.md)|Repository without IQueryable|backend|Accepted|
|[0004](0004-backend-audit-via-module-outbox.md)|Audit via module outbox|backend|Accepted|
|[0005](0005-backend-database-migrations.md)|Migrations: FluentMigrator per module|backend|Accepted|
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
|[0017](0017-framework-devcontainer-and-local-dependencies.md)|Devcontainer and local dependencies|framework|Accepted|
|[0018](0018-backend-result-api.md)|Result API|backend|Accepted|
|[0019](0019-backend-messaging-abstraction.md)|Messaging behind ports|backend|Accepted|
|[0020](0020-backend-jobs-abstraction.md)|Background jobs behind ports|backend|Accepted|
|[0021](0021-backend-reliability.md)|Reliability: transactions, idempotency, retry|backend|Accepted|
|[0022](0022-framework-build-bootstrap-and-self-consumption.md)|Build bootstrap, self-consumption, lock files|framework|Accepted|
|[0023](0023-backend-typed-ids.md)|Typed IDs: attribute, catalog, JSON|backend|Accepted|
|[0024](0024-backend-context-propagation-and-names.md)|Context propagation, module names, tenant id|backend|Accepted|
|[0025](0025-backend-idempotency-transaction-design.md)|Idempotency: one transaction, stored answers|backend|Accepted|
|[0026](0026-security-frontend-sign-in-via-own-bff.md)|Frontend sign-in through the host's own BFF|security|Accepted|
|[0027](0027-frontend-styling-i18n-codegen-and-size.md)|Frontend: tokens, BEM CSS modules, own ICU port (i18n: see ADR-0045), QUERY codegen, size budget|frontend|Accepted|
|[0028](0028-frontend-in-the-app-template.md)|Frontend in the app template: local tarballs, host-served build|frontend|Accepted|
|[0029](0029-testing-fixtures-refuse-unstubbed-outbound-http.md)|Test fixtures refuse outbound HTTP unless stubbed|testing|Accepted|
|[0030](0030-backend-startup-validation-skipped-at-build-time-openapi.md)|Start-up validation is skipped during the build-time OpenAPI run|backend|Accepted|
|[0031](0031-backend-schema-name-collisions-fail-the-document.md)|Schema name collisions fail the OpenAPI document|backend|Accepted|
|[0032](0032-security-csp-chosen-by-response-content-type.md)|Content Security Policy chosen by response content type|security|Accepted|
|[0033](0033-framework-a-host-with-zero-modules-is-valid.md)|A host with zero modules is valid|framework|Accepted|
|[0034](0034-framework-factory-job-runtime.md)|Factory job runtime (moved to ModeratoFactory ADR-0001)|framework|Moved|
|[0035](0035-framework-factory-pricing-and-scaling.md)|Factory pricing and scaling (moved to ModeratoFactory ADR-0002)|framework|Moved|
|[0036](0036-security-authentication-schemes-and-identities.md)|Authentication schemes, logins, one role source|security|Accepted|
|[0037](0037-framework-security-scanning-and-dependency-updates.md)|Security scanning and dependency updates: GitHub vs Aikido vs OSS, Renovate, Dependabot alerts|framework|Accepted|
|[0038](0038-framework-branching-and-release-strategy.md)|Branching and release: trunk, release branches, upstream-first backports|framework|Accepted|
|[0039](0039-security-permission-granularity.md)|Permission granularity: the module decides, framework modules go fine-grained|security|Accepted|
|[0040](0040-frontend-ui-contract-binding-and-micro-frontends.md)|UI contract binding: build time, one shareable binding module for micro frontends|frontend|Accepted|
|[0041](0041-backend-long-running-processes.md)|Long-running processes: choreography, timeout helper, process-manager aggregate; durable workflows and Logic Apps documented|backend|Accepted|
|[0042](0042-framework-package-levels-and-value-objects.md)|Package dependency levels, generated value objects, no error shortcuts|framework|Accepted|
|[0043](0043-backend-ids-assigned-elsewhere.md)|IDs assigned elsewhere: own local type naming its owner, no `New`|backend|Accepted|
|[0044](0044-backend-module-edges-hosts-and-route-prefixes.md)|Module edges, web and worker hosts, route prefixes owned by the host|backend|Accepted|
|[0045](0045-frontend-icu-via-formatjs-and-shared-vectors.md)|ICU via FormatJS in the frontend, vectors shared with the backend|frontend|Accepted|
|[0046](0046-process-app-versions-from-git-tags.md)|App versions from git tags (MinVer, CalVer), version header, new version banner|process|Accepted|
|[0047](0047-security-app-like-sessions-and-pwa.md)|App-like sessions: server-side session store, silent re-login, revocation; PWA app shell|security|Accepted|
|[0048](0048-frontend-api-client-generated-by-orval.md)|API client generated by orval: typed fetch functions, version in the body, QUERY as queries|frontend|Accepted|
|[0049](0049-security-resource-based-authorization-in-the-handler.md)|Resource-based authorization in the handler, one rule per resource|security|Proposed|
|[0050](0050-backend-ef-maps-the-aggregate-directly.md)|EF Core maps the aggregate directly; children are owned child tables, JSON only via EF Core|backend|Accepted|
|[0051](0051-backend-host-program-one-line-per-capability.md)|Host Program.cs: one line per capability, UseModerato with a documented eject|backend|Proposed|
|[0052](0052-frontend-browser-support-from-browserslist.md)|Browser support from the app's browserslist, blocked explicitly; noscript, `<html lang>`|frontend|Accepted|
|[0053](0053-frontend-form-validation-with-zod-mini.md)|Form validation with a hand-written Zod 4 mini schema per form|frontend|Accepted|
|[0054](0054-frontend-environment-banner-from-host-config.md)|Environment banner from the host's config.json, `Moderato-Environment` header fallback; frontend hosting in Moderato.Hosting|frontend|Accepted|
|[0055](0055-frontend-server-problems-as-one-form-message.md)|A failed save is one message above the form; uncaught server validation is logged|frontend|Accepted|
|[0056](0056-frontend-list-state-in-the-url.md)|List state in the URL: shell `useListSearch` over the contracts, TanStack Table inside the adapter|frontend|Accepted|
|[0057](0057-framework-reusable-modules.md)|Reusable modules: lockstep version, in the framework repo, extension by inheritance|framework|Accepted|
|[0058](0058-backend-layered-settings.md)|Layered settings: features and values in one system, secrets by reference, editions modelled|backend|Accepted|
|[0059](0059-backend-file-storage.md)|File storage: one upload zone, scan before use, access checked by the owning module|backend|Accepted|
|[0060](0060-frontend-ui-building-blocks.md)|UI building blocks: one big base, dedicated UI modules for specials, the contract is the spec, a done bar with a real browser|frontend|Accepted|
|[0061](0061-security-role-assignments-and-list-visibility.md)|Role assignments on fixed levels, and lists filtered by the user's units|security|Accepted|
|[0062](0062-security-aspnetcore-identity-as-the-user-store.md)|ASP.NET Core Identity is the user store for every sign-in scheme|security|Accepted|
|[0063](0063-security-features-that-open-a-door-are-opt-in.md)|Features that open a door are opt-in: own package, one visible line|security|Accepted|
|[0064](0064-backend-tenant-model.md)|Tenant model: catalog in the database, GUID id plus slug, tenant resolvers, a session per tenant|backend|Accepted|
|[0065](0065-backend-unit-model.md)|Unit model: the app names its unit types, each entity declares its level|backend|Accepted|
|[0066](0066-security-the-app-is-its-own-authorization-server.md)|The app is its own OAuth 2.1 authorization server, on OpenIddict|security|Accepted|
|[0067](0067-backend-mcp-hosting-on-the-official-sdk.md)|MCP hosting on the official C# SDK, stateless|backend|Accepted|
|[0068](0068-security-permissions-do-not-travel-in-messages-and-jobs.md)|Permissions do not travel; messages and jobs run as system work|security|Accepted|
|[0069](0069-security-sign-in-pages-in-their-own-bundle.md)|Sign-in pages are their own bundle at /account|security|Accepted|
|[0070](0070-backend-mail.md)|Mail: typed mails, encrypted while waiting, filled in when sending|backend|Accepted|
|[0071](0071-backend-notifications.md)|Notifications: types in code, channels chosen by the client app, on top of mail|backend|Accepted|
|[0072](0072-backend-handler-contract.md)|One fixed contract for use-case handlers: `IQueryHandler`, `ICommandHandler`|backend|Accepted|
