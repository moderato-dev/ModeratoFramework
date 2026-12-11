# Templates

`project/`: the copyable project folder (`moderato-app` generates the same files, minus the frontend ones); replace `<...>` and `YOUR-ORG` / `YOUR-FEED`.

|File|Purpose|
|-|-|
|`CLAUDE.md`|Project choices; conventions come from plugins|
|`.claude/settings.json`|Marketplace + enabled plugins|
|`global.json`|.NET SDK + `Moderato.Sdk` version (= framework version)|
|`Directory.Build.props`|Applies `Moderato.Sdk`|
|`Directory.Packages.props`|Versions of non-Moderato packages|
|`.editorconfig`|IDE formatting only|
|`.azuredevops/pull_request_template.md`|PR template with DoD|
|`docs/adr/README.md`|Project ADR index|
|`nuget.config`, `.npmrc`|Moderato packages only from the Moderato feed (ADR-0013)|

## Generators
`dotnet new install Moderato.Templates`; built from `templates/{app,module,feature}` (derived from `tests/Banking`), tested by `node scripts/template-smoke.mjs`. Details: [Moderato.Templates](../claude/plugins/moderato-dotnet/skills/packages/references/Moderato.Templates.md).

|Command|Creates|
|-|-|
|`dotnet new moderato-app -n <App>`|Solution: host, convention tests, devcontainer, compose, files above|
|`dotnet new moderato-module -n <M> --app <App>`|All module projects and tests|
|`dotnet new moderato-feature -n <UseCase> --module <M> --aggregate <A> --kind command\|query`|Contract, errors, handler, endpoint, failing-first tests|
|`turbo gen moderato-feature`|Frontend feature package (planned)|
