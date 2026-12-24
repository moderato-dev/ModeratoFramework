# ADR-0006: Minimal dependencies, nothing paid

Accepted · framework · 2026-12-07

Amendment decided 2026-12-16: devDependency minors automerge on green CI (ADR-0037)

## Context
- Popular libraries are often unneeded, add hidden complexity, and some became commercial.
- Major upgrades can change licenses and behaviour.

## Decision
- Standard .NET / ASP.NET Core / React first. A new package needs a clear benefit and human approval.

|Not used|Instead|
|-|-|
|MediatR|Endpoint calls handler|
|AutoMapper|Explicit mapping|
|FluentValidation|Data annotations|
|FluentAssertions|xUnit `Assert` + extensions|
|Polly directly|`Microsoft.Extensions.Http.Resilience`|
|ArchUnitNET / NetArchTest|Analyzers + `Moderato.Testing.Architecture`|
|Duende BFF / IdentityServer|`Microsoft.Identity.Web`, own BFF on the ASP.NET Core cookie + OpenID Connect handlers (`Moderato.AspNetCore.Bff`; YARP only for a separately hosted API), own token `DelegatingHandler`; OpenIddict as authorization server (ADR-0066)|

- Patch updates auto-merge when green; minor later; major always human.

## Consequences
- A bit more own code; `Directory.Packages.props` / `package.json` = approved package list.
