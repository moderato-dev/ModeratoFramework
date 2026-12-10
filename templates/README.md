# Templates

`project/`: copy into a new repo until `moderato-app` exists; replace `<...>` and `YOUR-ORG` / `YOUR-FEED`.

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

## Planned generators
|Command|Creates|
|-|-|
|`dotnet new moderato-app`|Solution: host, Aspire AppHost, tests, files above|
|`dotnet new moderato-module --name <M>`|All module projects with correct references|
|`dotnet new moderato-feature --module <M> --name <UseCase>`|Request, response, handler, endpoint, error union, tests|
|`turbo gen moderato-feature`|Frontend feature package|
