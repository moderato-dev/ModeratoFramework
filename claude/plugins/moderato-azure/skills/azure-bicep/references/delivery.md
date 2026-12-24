# Delivery and operations

## Bicep
- Default template per profile; `.bicepparam` per env; lint always; what-if in PR where feasible.

## Azure Pipelines
|Stage|Contents|
|-|-|
|PR|Build (warnings = errors), unit/integration/convention tests, format, architecture rules, contract check, Aikido, AI review, Storybook build + axe per story, Bicep lint, coverage (info)|
|Deploy|`test` → `acceptance` → `production` (ADR-0046); smoke flows gate auto-deploy to `acc`; Playwright on temp env or release gate|

## Monitoring
- Alerts as code: failure rate, 5xx, latency, dependency failures, outbox backlog, with uploads also `moderato.files.infected` and `moderato.files.scan_failed` (any value > 0); one dashboard per app.
- Application Insights default; other sinks possible.
- Health probes: `/health/live`, `/health/ready`.

## Releases and backups
- Apps: tags `vYYYY.N.P`, hotfix from the live tag on `hotfix/YYYY.N` (ADR-0046). Packages: version + changelog from Conventional Commits.
- Backups/restore: per project.
