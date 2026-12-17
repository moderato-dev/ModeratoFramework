# Moderato.Cli

The start CLI: one command turns an empty repository into a Moderato app that builds. A .NET tool package (command `moderato`), run with the native `dnx` of .NET 10+.

## Install
Nothing to install: `dnx Moderato.Cli new <App>` (= `dotnet tool exec Moderato.Cli`) fetches the tool from the Moderato feed (ADR-0013). Its version is the framework version: it installs `Moderato.Templates` of the same version.

An empty repository has no `nuget.config` yet (the generated app brings its own), so `dnx` and `dotnet new install` need the feed once per machine, in the user-level NuGet config; GitHub Packages needs a token also to read (a classic PAT with `read:packages`, as `MODERATO_PACKAGES_TOKEN` in the app's `nuget.config`):
```bash
dotnet nuget add source https://nuget.pkg.github.com/moderato-dev/index.json --name moderato \
  --username <github-user> --password "$MODERATO_PACKAGES_TOKEN" --store-password-in-clear-text
```
CI: the same command with the pipeline's secret variable, before the `dnx` step.

## Use
```bash
dnx Moderato.Cli new Ticketing                          # a person: asks for the missing values (auth until one is chosen)
dnx Moderato.Cli new Ticketing --yes --auth fake --worker   # never asks: missing values take their defaults; --auth is required
dnx -y Moderato.Cli new --from app.json                 # an AI or CI: answers file, validated against the schema (dnx's -y: no download prompt)
dnx Moderato.Cli new Ticketing --yes --dry-run          # prints the answers (JSON, reusable as --from) and the plan
dnx Moderato.Cli schema                                 # the JSON Schema of every parameter
dnx Moderato.Cli help auth                              # one parameter: values, default, when to ask
```

`new` runs these steps in order (`--dry-run` prints them; the first failing step stops the run, removes `.moderato-new` and says how to go on: run again, again with `--force`, or the build commands left):
1. `dotnet new install Moderato.Templates::<version>` (from `--local-feed` too, when given).
2. `dotnet new moderato-app` into `.moderato-new/` with the template parameters; the CLI never re-implements the template.
3. Moves the files into the app root: an existing README or LICENSE (any form) stays the only one; an existing `.gitignore` / `.gitattributes` keeps its own lines after the generated ones.
4. `.claude/settings.json`: marketplace `github` `moderato-dev/ModeratoFramework` with `ref` `v<version>` (no ref for `0.0.0-dev`: the default branch), plugin `moderato@moderato` enabled; other settings kept.
5. Fills the `CLAUDE.md` choices table and description; an undecided answer keeps the `<...>` placeholder, so the AI working in the app asks later.
6. First build (skip: `--no-build`): `dotnet build <App>.slnx`, `pnpm install`, `pnpm api:generate`, `pnpm build`.

## Configure
|Setting|Default|Meaning|
|-|-|-|
|Parameters (`--auth` (required: `fake\|oidc\|windows\|local\|none`, ADR-0036), `--worker`, `--tenants` (comma separated ids; schema keywords `pattern` and `x-unique-list` reject bad or duplicate ids), `--modules` (comma separated PascalCase names, not the app name or `Audit`; CLI-only: after the files are moved, `dotnet new moderato-module -n <Name> --app <App>` runs per module in order, so the app starts with its modules), `--hosting`, `--time-zone`, `--tickets`, `--ticket-key`, `--description`, `--local-feed`, `--local-js`)|schema defaults|One home: `moderato-app.schema.json` in the tool (`moderato schema`, `moderato help <topic>`); `x-ask` says when to ask, `x-template-parameter` marks the ones passed to `dotnet new`|
|`--from <file.json>`|none|Answers file; flags override it; unknown properties and wrong values fail before anything runs|
|`--yes`|asks|Never ask. Also non-interactive: `--from`, `CI` or `TF_BUILD` set, input not a terminal. A missing name or `--auth` then fails instead of asking (`auth: required; pass --auth fake\|oidc\|windows\|local\|none`) and nothing is generated|
|`--output`, `-o`|current folder|App root. Empty = missing, or only `.git`, `README*`, `LICENSE*`, `.gitignore`, `.gitattributes`; anything else needs `--force` (generated files replace existing ones)|
|`--dry-run`, `--no-build`|off|Plan only; skip the first build|
|`--local-feed`, `--local-js`|none|Framework development; a local build of the tool (`0.0.0-dev`) refuses to run without `--local-feed` (no templates of that version are published). No trailing slash, no `< > &` or quotes|

## Rules
- The schema mirrors the `moderato-app` parameters: `MirroringTheTemplateParameters` fails when `template.json` gains a parameter the schema lacks (only `moderatoVersion` is set by the CLI). New choices belong in the template first.
- Gate: `node scripts/cli-smoke.mjs` (CI job `cli-smoke`: the CLI, the app template's parameters, `CLAUDE.md` and `.claude/`; nightly: always) packs the tool and runs it through `dotnet tool exec` with an answers file in a fresh repository.
- Templates: [Moderato.Templates](Moderato.Templates.md).
