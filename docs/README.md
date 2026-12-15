# Docs

Map of all documentation. Rules: [ADR-0014](adr/0014-framework-documentation.md). AI index: [/llms.txt](../llms.txt).

## Where to document what
|Fact|Home|
|-|-|
|Convention (rule)|Skill reference in `claude/plugins/<plugin>/skills/<skill>/references/`|
|Why|ADR in `docs/adr/` (skills cite the number only)|
|Package use: install, adopt, configure|`moderato-dotnet/skills/packages/references/<Package>.md` (packed as the package README)|
|API detail|XML doc comments|
|Example|Banking sample code; snippets match it|
|Behaviour|Test names|
|What changed|`CHANGELOG.md` (generated from PR titles)|
|Breaking change, upgrade steps|`moderato-engineering/skills/upgrade/versions/<version>.md`|
|Project-specific|Project `CLAUDE.md` and project ADRs|
|Work to do, open decisions|GitHub Issues (milestones, labels); the decision itself goes in an ADR|
|How the framework is kept in sync and green|`docs/MAINTAINING.md`|

## Skills
|Area|Skill|
|-|-|
|Backend, example feature|`moderato-dotnet/dotnet-backend`|
|Backend tests|`moderato-dotnet/dotnet-testing`|
|Packages|`moderato-dotnet/packages`|
|Frontend · tests|`moderato-react/react-frontend` · `frontend-testing`|
|Azure, Bicep, pipelines, ops|`moderato-azure/azure-bicep`|
|Git, PRs, whitelist|`moderato-engineering/git-workflow`|
|Security · observability · localization|`moderato-engineering/security` · `observability` · `localization`|
|Review, DoD|`moderato-engineering/review`|
|Upgrades|`moderato-engineering/upgrade`|

## Roadmap
Order: foundation → templates → Banking sample on templates + packages. TDD throughout; tests are the living documentation.

|Item|Status|
|-|-|
|`Moderato.Sdk`, core and edge packages (`src/README.md`)|Built; publish to the feed: next|
|`dotnet new moderato-app/-module/-feature` (the app includes the web frontend, ADR-0028)|Built (`template-smoke`)|
|Banking reference (`tests/Banking`, validates the example feature)|Built|
|`turbo gen` generators, `@moderato/*` packages|Built|
|Ticketing sample (`samples/Ticketing`, built with the templates and plugins)|Next|
|Versioned docs site + remote MCP (ADR-0016)|Next|
|Deterministic outer harness (headless Claude)|Later|
|Security deep dive (OWASP ASVS 5.0)|Later|
