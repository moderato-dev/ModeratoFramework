# Docs

Map of all documentation. Rules: [ADR-0014](adr/0014-framework-documentation.md). AI index: `llms.txt`, made at a release: in its tag and attached to the GitHub release (locally: `node scripts/build-llms-txt.mjs`).

## Where to document what
|Fact|Home|
|-|-|
|Convention (rule)|Skill reference in `claude/plugins/<plugin>/skills/<skill>/references/`|
|Why|ADR in `docs/adr/` (skills cite the number only)|
|Package use: install, adopt, configure|`moderato-dotnet/skills/packages/references/<Package>.md` (packed as the package README)|
|API detail|XML doc comments|
|UI component: props, events, behaviour|TSDoc in its contract (`ui-contracts`); its page, the catalogue and the Storybook docs are generated (ADR-0060)|
|Example|A region in the Banking code (`tests/Banking`), compiled and proven by a test; skills inject it (`docs/MAINTAINING.md`, Snippets)|
|Behaviour|Test names|
|What changed|`CHANGELOG.md` (generated from PR titles)|
|Breaking change, upgrade steps|`moderato-engineering/skills/upgrade/versions/<version>.md`|
|Project-specific|Project `CLAUDE.md` and project ADRs|
|Work to do, open decisions|GitHub Issues (milestones, labels); the decision itself goes in an ADR|
|How the framework is kept in sync and green|`docs/MAINTAINING.md`|
|Term / vocabulary|`docs/GLOSSARY.md`|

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
GitHub milestones are the roadmap: one per release (`docs/MAINTAINING.md`, Git and releases), then `Later`. What is built: `README.md` (Contents).
